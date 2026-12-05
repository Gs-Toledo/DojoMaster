using System.Net;
using System.Net.Http.Headers;
using DojoMaster.Services.Abstractions;
using Microsoft.Extensions.Options;

namespace DojoMaster.Infrastructure.Storage;

public sealed class S3CompatibleFileStorage(
    HttpClient httpClient,
    IOptions<S3StorageOptions> options) : IFileStorage
{
    private readonly S3StorageOptions _options = options.Value;

    public async Task<string> SaveBase64Async(
        string folder,
        string fileNamePrefix,
        string base64Content,
        string contentType,
        CancellationToken ct = default)
    {
        var rawBase64 = base64Content.Trim();
        var commaIndex = rawBase64.IndexOf(',');
        if (commaIndex >= 0)
        {
            rawBase64 = rawBase64[(commaIndex + 1)..];
        }

        var bytes = Convert.FromBase64String(rawBase64);
        await using var stream = new MemoryStream(bytes);
        return await SaveStreamAsync(folder, fileNamePrefix, stream, contentType, ct);
    }

    public async Task<string> SaveStreamAsync(
        string folder,
        string fileNamePrefix,
        Stream content,
        string contentType,
        CancellationToken ct = default)
    {
        var safeFolder = SanitizeFolder(folder);
        var safePrefix = SanitizeSegment(fileNamePrefix);
        var extension = ResolveExtension(contentType);
        var fileName = $"{safePrefix}-{Guid.NewGuid():N}{extension}";

        var storageKey = string.IsNullOrEmpty(safeFolder)
            ? fileName
            : $"{safeFolder}/{fileName}";

        await using var ms = new MemoryStream();
        await content.CopyToAsync(ms, ct);
        var payload = ms.ToArray();

        var uri = BuildObjectUri(storageKey);
        using var request = new HttpRequestMessage(HttpMethod.Put, uri)
        {
            Content = new ByteArrayContent(payload)
        };
        request.Content.Headers.ContentType = new MediaTypeHeaderValue(
            string.IsNullOrWhiteSpace(contentType) ? "application/octet-stream" : contentType);

        AwsSigV4Signer.SignRequest(
            request,
            payload,
            _options.AccessKeyId,
            _options.SecretAccessKey,
            ResolveRegion(),
            DateTime.UtcNow);

        using var response = await httpClient.SendAsync(request, ct);
        response.EnsureSuccessStatusCode();
        return storageKey;
    }

    public async Task<byte[]?> ReadBytesAsync(string storageKey, CancellationToken ct = default)
    {
        var normalizedKey = NormalizeStorageKey(storageKey);
        var uri = BuildObjectUri(normalizedKey);

        using var request = new HttpRequestMessage(HttpMethod.Get, uri);
        AwsSigV4Signer.SignRequest(
            request,
            [],
            _options.AccessKeyId,
            _options.SecretAccessKey,
            ResolveRegion(),
            DateTime.UtcNow);

        using var response = await httpClient.SendAsync(request, ct);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadAsByteArrayAsync(ct);
    }

    public async Task DeleteAsync(string storageKey, CancellationToken ct = default)
    {
        var normalizedKey = NormalizeStorageKey(storageKey);
        var uri = BuildObjectUri(normalizedKey);

        using var request = new HttpRequestMessage(HttpMethod.Delete, uri);
        AwsSigV4Signer.SignRequest(
            request,
            [],
            _options.AccessKeyId,
            _options.SecretAccessKey,
            ResolveRegion(),
            DateTime.UtcNow);

        using var response = await httpClient.SendAsync(request, ct);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return;
        }

        response.EnsureSuccessStatusCode();
    }

    public string GetPresignedUrl(string storageKey, TimeSpan? ttl = null)
    {
        var normalizedKey = NormalizeStorageKey(storageKey);
        var effectiveTtl = ttl ?? TimeSpan.FromSeconds(Math.Max(60, _options.DefaultPresignedTtlSeconds));
        var uri = BuildObjectUri(normalizedKey);

        return AwsSigV4Signer.CreatePresignedGetUrl(
            uri,
            _options.AccessKeyId,
            _options.SecretAccessKey,
            ResolveRegion(),
            effectiveTtl,
            DateTime.UtcNow);
    }

    private Uri BuildObjectUri(string normalizedKey)
    {
        if (string.IsNullOrWhiteSpace(_options.BucketName))
        {
            throw new InvalidOperationException("Storage:S3:BucketName is required.");
        }

        var region = ResolveRegion();
        var endpoint = string.IsNullOrWhiteSpace(_options.Endpoint)
            ? $"https://s3.{region}.amazonaws.com"
            : _options.Endpoint.TrimEnd('/');

        if (_options.ForcePathStyle)
        {
            return new Uri($"{endpoint}/{_options.BucketName}/{normalizedKey}");
        }

        var endpointUri = new Uri(endpoint);
        var portPart = endpointUri.IsDefaultPort ? string.Empty : $":{endpointUri.Port}";
        return new Uri($"{endpointUri.Scheme}://{_options.BucketName}.{endpointUri.Host}{portPart}/{normalizedKey}");
    }

    private string ResolveRegion() =>
        string.IsNullOrWhiteSpace(_options.Region) ? "auto" : _options.Region.Trim();

    private static string NormalizeStorageKey(string storageKey)
    {
        if (string.IsNullOrWhiteSpace(storageKey))
        {
            throw new InvalidOperationException("Storage key cannot be empty.");
        }

        var normalized = storageKey.Replace('\\', '/').TrimStart('/');
        var segments = normalized.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (segments.Length == 0 || segments.Any(s => s is "." or ".."))
        {
            throw new InvalidOperationException("Invalid storage key path.");
        }

        return string.Join('/', segments);
    }

    private static string SanitizeFolder(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        var segments = value
            .Split(['/', '\\'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(s => new string(s.Where(c => char.IsLetterOrDigit(c) || c is '-' or '_').ToArray()))
            .Where(s => !string.IsNullOrEmpty(s))
            .ToArray();

        return segments.Length == 0 ? string.Empty : string.Join('/', segments);
    }

    private static string SanitizeSegment(string value)
    {
        var cleaned = new string(value
            .Trim()
            .Where(c => char.IsLetterOrDigit(c) || c is '-' or '_')
            .ToArray());

        return string.IsNullOrEmpty(cleaned) ? "file" : cleaned;
    }

    private static string ResolveExtension(string contentType) =>
        contentType.Trim().ToLowerInvariant() switch
        {
            "image/png" => ".png",
            "image/jpeg" or "image/jpg" => ".jpg",
            "image/webp" => ".webp",
            "application/pdf" => ".pdf",
            _ => ".bin"
        };
}
