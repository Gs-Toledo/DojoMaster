using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace DojoMaster.Infrastructure.Storage;

public static class AwsSigV4Signer
{
    public const string ServiceName = "s3";
    public const int MaxPresignedTtlSeconds = 604800; // 7 days (SigV4 maximum)

    public static void SignRequest(
        HttpRequestMessage request,
        byte[] payloadBytes,
        string accessKeyId,
        string secretAccessKey,
        string region,
        DateTime utcNow)
    {
        var uri = request.RequestUri ?? throw new InvalidOperationException("RequestUri is required.");
        var amzDate = utcNow.ToString("yyyyMMddTHHmmssZ", CultureInfo.InvariantCulture);
        var dateStamp = utcNow.ToString("yyyyMMdd", CultureInfo.InvariantCulture);
        var payloadHash = Sha256Hex(payloadBytes);
        var host = uri.IsDefaultPort ? uri.Host : $"{uri.Host}:{uri.Port}";

        request.Headers.Host = host;
        request.Headers.Remove("x-amz-date");
        request.Headers.TryAddWithoutValidation("x-amz-date", amzDate);
        request.Headers.Remove("x-amz-content-sha256");
        request.Headers.TryAddWithoutValidation("x-amz-content-sha256", payloadHash);

        var canonicalUri = EncodePath(uri.AbsolutePath);
        var canonicalQueryString = BuildCanonicalQueryString(uri.Query);
        var canonicalHeaders =
            $"host:{host}\n" +
            $"x-amz-content-sha256:{payloadHash}\n" +
            $"x-amz-date:{amzDate}\n";
        const string signedHeaders = "host;x-amz-content-sha256;x-amz-date";

        var canonicalRequest =
            $"{request.Method.Method}\n" +
            $"{canonicalUri}\n" +
            $"{canonicalQueryString}\n" +
            $"{canonicalHeaders}\n" +
            $"{signedHeaders}\n" +
            $"{payloadHash}";

        var credentialScope = $"{dateStamp}/{region}/{ServiceName}/aws4_request";
        var stringToSign =
            $"AWS4-HMAC-SHA256\n" +
            $"{amzDate}\n" +
            $"{credentialScope}\n" +
            $"{Sha256Hex(Encoding.UTF8.GetBytes(canonicalRequest))}";

        var signingKey = DeriveSigningKey(secretAccessKey, dateStamp, region, ServiceName);
        var signature = Convert.ToHexString(HmacSha256(signingKey, stringToSign)).ToLowerInvariant();

        var authHeader =
            $"AWS4-HMAC-SHA256 Credential={accessKeyId}/{credentialScope}, SignedHeaders={signedHeaders}, Signature={signature}";
        request.Headers.TryAddWithoutValidation("Authorization", authHeader);
    }

    public static string CreatePresignedGetUrl(
        Uri objectUri,
        string accessKeyId,
        string secretAccessKey,
        string region,
        TimeSpan ttl,
        DateTime utcNow)
    {
        var clampedSeconds = Math.Clamp((int)Math.Ceiling(ttl.TotalSeconds), 1, MaxPresignedTtlSeconds);
        var amzDate = utcNow.ToString("yyyyMMddTHHmmssZ", CultureInfo.InvariantCulture);
        var dateStamp = utcNow.ToString("yyyyMMdd", CultureInfo.InvariantCulture);
        var credentialScope = $"{dateStamp}/{region}/{ServiceName}/aws4_request";
        var host = objectUri.IsDefaultPort ? objectUri.Host : $"{objectUri.Host}:{objectUri.Port}";

        var queryParams = new SortedDictionary<string, string>(StringComparer.Ordinal)
        {
            ["X-Amz-Algorithm"] = "AWS4-HMAC-SHA256",
            ["X-Amz-Credential"] = $"{accessKeyId}/{credentialScope}",
            ["X-Amz-Date"] = amzDate,
            ["X-Amz-Expires"] = clampedSeconds.ToString(CultureInfo.InvariantCulture),
            ["X-Amz-SignedHeaders"] = "host"
        };

        var canonicalQuery = string.Join(
            "&",
            queryParams.Select(kv => $"{AwsEncode(kv.Key)}={AwsEncode(kv.Value)}"));

        var canonicalUri = EncodePath(objectUri.AbsolutePath);
        var canonicalHeaders = $"host:{host}\n";
        var canonicalRequest =
            $"GET\n" +
            $"{canonicalUri}\n" +
            $"{canonicalQuery}\n" +
            $"{canonicalHeaders}\n" +
            $"host\n" +
            $"UNSIGNED-PAYLOAD";

        var stringToSign =
            $"AWS4-HMAC-SHA256\n" +
            $"{amzDate}\n" +
            $"{credentialScope}\n" +
            $"{Sha256Hex(Encoding.UTF8.GetBytes(canonicalRequest))}";

        var signingKey = DeriveSigningKey(secretAccessKey, dateStamp, region, ServiceName);
        var signature = Convert.ToHexString(HmacSha256(signingKey, stringToSign)).ToLowerInvariant();

        var baseUri = $"{objectUri.Scheme}://{host}{canonicalUri}";
        return $"{baseUri}?{canonicalQuery}&X-Amz-Signature={signature}";
    }

    private static byte[] DeriveSigningKey(string secretAccessKey, string dateStamp, string region, string service)
    {
        var kDate = HmacSha256(Encoding.UTF8.GetBytes("AWS4" + secretAccessKey), dateStamp);
        var kRegion = HmacSha256(kDate, region);
        var kService = HmacSha256(kRegion, service);
        return HmacSha256(kService, "aws4_request");
    }

    private static byte[] HmacSha256(byte[] key, string data)
    {
        using var hmac = new HMACSHA256(key);
        return hmac.ComputeHash(Encoding.UTF8.GetBytes(data));
    }

    private static string Sha256Hex(byte[] data) =>
        Convert.ToHexString(SHA256.HashData(data)).ToLowerInvariant();

    private static string EncodePath(string path)
    {
        if (string.IsNullOrEmpty(path))
        {
            return "/";
        }

        var segments = path.Split('/');
        return string.Join('/', segments.Select(AwsEncode));
    }

    private static string BuildCanonicalQueryString(string rawQuery)
    {
        if (string.IsNullOrWhiteSpace(rawQuery))
        {
            return string.Empty;
        }

        var trimmed = rawQuery.TrimStart('?');
        var pairs = trimmed
            .Split('&', StringSplitOptions.RemoveEmptyEntries)
            .Select(part =>
            {
                var idx = part.IndexOf('=');
                if (idx < 0)
                {
                    return (Key: Uri.UnescapeDataString(part), Value: string.Empty);
                }

                return (
                    Key: Uri.UnescapeDataString(part[..idx]),
                    Value: Uri.UnescapeDataString(part[(idx + 1)..]));
            })
            .OrderBy(p => p.Key, StringComparer.Ordinal)
            .ThenBy(p => p.Value, StringComparer.Ordinal);

        return string.Join("&", pairs.Select(p => $"{AwsEncode(p.Key)}={AwsEncode(p.Value)}"));
    }

    private static string AwsEncode(string value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return string.Empty;
        }

        var sb = new StringBuilder(value.Length);
        foreach (var b in Encoding.UTF8.GetBytes(value))
        {
            var c = (char)b;
            if ((c >= 'A' && c <= 'Z')
                || (c >= 'a' && c <= 'z')
                || (c >= '0' && c <= '9')
                || c is '-' or '_' or '.' or '~')
            {
                sb.Append(c);
            }
            else
            {
                sb.Append('%');
                sb.Append(b.ToString("X2", CultureInfo.InvariantCulture));
            }
        }

        return sb.ToString();
    }
}
