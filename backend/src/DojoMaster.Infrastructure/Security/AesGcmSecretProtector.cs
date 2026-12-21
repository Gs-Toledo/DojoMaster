using System.Security.Cryptography;
using System.Text;
using DojoMaster.Services.Abstractions;
using Microsoft.Extensions.Configuration;

namespace DojoMaster.Infrastructure.Security;

public sealed class AesGcmSecretProtector : ISecretProtector
{
    private const string Prefix = "v1:";
    private const int NonceSize = 12;
    private const int TagSize = 16;

    private readonly byte[] _key;

    public AesGcmSecretProtector(IConfiguration configuration)
    {
        var rawSecret = configuration["Security:EncryptionKey"];
        if (string.IsNullOrWhiteSpace(rawSecret))
        {
            rawSecret = configuration["Jwt:Key"];
        }

        if (string.IsNullOrWhiteSpace(rawSecret))
        {
            throw new InvalidOperationException("Security:EncryptionKey or Jwt:Key is required to initialize secret protection.");
        }

        _key = SHA256.HashData(Encoding.UTF8.GetBytes(rawSecret));
    }

    public string Protect(string plaintext)
    {
        if (string.IsNullOrEmpty(plaintext))
        {
            return string.Empty;
        }

        var plainBytes = Encoding.UTF8.GetBytes(plaintext);
        var nonce = RandomNumberGenerator.GetBytes(NonceSize);
        var cipherBytes = new byte[plainBytes.Length];
        var tag = new byte[TagSize];

        using var aes = new AesGcm(_key, TagSize);
        aes.Encrypt(nonce, plainBytes, cipherBytes, tag);

        var combined = new byte[NonceSize + TagSize + cipherBytes.Length];
        Buffer.BlockCopy(nonce, 0, combined, 0, NonceSize);
        Buffer.BlockCopy(tag, 0, combined, NonceSize, TagSize);
        Buffer.BlockCopy(cipherBytes, 0, combined, NonceSize + TagSize, cipherBytes.Length);

        return Prefix + Convert.ToBase64String(combined);
    }

    public string Unprotect(string ciphertext)
    {
        if (string.IsNullOrEmpty(ciphertext))
        {
            return string.Empty;
        }

        if (!ciphertext.StartsWith(Prefix, StringComparison.Ordinal))
        {
            throw new CryptographicException("Unsupported ciphertext format.");
        }

        var combined = Convert.FromBase64String(ciphertext[Prefix.Length..]);
        if (combined.Length < NonceSize + TagSize)
        {
            throw new CryptographicException("Invalid ciphertext length.");
        }

        var nonce = combined[..NonceSize];
        var tag = combined[NonceSize..(NonceSize + TagSize)];
        var cipherBytes = combined[(NonceSize + TagSize)..];
        var plainBytes = new byte[cipherBytes.Length];

        using var aes = new AesGcm(_key, TagSize);
        aes.Decrypt(nonce, cipherBytes, tag, plainBytes);

        return Encoding.UTF8.GetString(plainBytes);
    }
}
