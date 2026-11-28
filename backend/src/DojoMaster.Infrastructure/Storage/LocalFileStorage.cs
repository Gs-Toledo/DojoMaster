using DojoMaster.Services.Abstractions;
using Microsoft.Extensions.Configuration;

namespace DojoMaster.Infrastructure.Storage;

public sealed class LocalFileStorage : IFileStorage
{
    private readonly string _basePath;

    public LocalFileStorage(IConfiguration configuration)
    {
        var configuredPath = configuration["Storage:LocalBasePath"];
        _basePath = string.IsNullOrWhiteSpace(configuredPath)
            ? Path.Combine(Path.GetTempPath(), "dojomaster-storage")
            : configuredPath;

        Directory.CreateDirectory(_basePath);
    }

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

        var fullPath = ResolveSafePath(storageKey);
        var directory = Path.GetDirectoryName(fullPath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        await using var fileStream = new FileStream(
            fullPath,
            FileMode.Create,
            FileAccess.Write,
            FileShare.None,
            bufferSize: 81920,
            useAsync: true);

        await content.CopyToAsync(fileStream, ct);
        return storageKey;
    }

    public async Task<byte[]?> ReadBytesAsync(string storageKey, CancellationToken ct = default)
    {
        var fullPath = ResolveSafePath(storageKey);
        if (!File.Exists(fullPath))
        {
            return null;
        }

        return await File.ReadAllBytesAsync(fullPath, ct);
    }

    public Task DeleteAsync(string storageKey, CancellationToken ct = default)
    {
        var fullPath = ResolveSafePath(storageKey);
        if (File.Exists(fullPath))
        {
            File.Delete(fullPath);
        }

        return Task.CompletedTask;
    }

    public string GetPresignedUrl(string storageKey, TimeSpan? ttl = null)
    {
        var normalizedKey = storageKey.Replace('\\', '/').TrimStart('/');
        if (ttl is null)
        {
            return $"/storage/{normalizedKey}";
        }

        var expires = DateTimeOffset.UtcNow.Add(ttl.Value).ToUnixTimeSeconds();
        return $"/storage/{normalizedKey}?expires={expires}";
    }

    private string ResolveSafePath(string storageKey)
    {
        var normalized = storageKey.Replace('/', Path.DirectorySeparatorChar).TrimStart(Path.DirectorySeparatorChar);
        var fullBasePath = Path.GetFullPath(_basePath);
        var baseWithSeparator = fullBasePath.EndsWith(Path.DirectorySeparatorChar)
            ? fullBasePath
            : fullBasePath + Path.DirectorySeparatorChar;
        var candidatePath = Path.GetFullPath(Path.Combine(fullBasePath, normalized));

        if (!candidatePath.StartsWith(baseWithSeparator, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Invalid storage key path.");
        }

        return candidatePath;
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
