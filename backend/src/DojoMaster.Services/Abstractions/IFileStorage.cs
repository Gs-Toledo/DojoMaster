namespace DojoMaster.Services.Abstractions;

public interface IFileStorage
{
    Task<string> SaveBase64Async(
        string folder,
        string fileNamePrefix,
        string base64Content,
        string contentType,
        CancellationToken ct = default);

    Task<string> SaveStreamAsync(
        string folder,
        string fileNamePrefix,
        Stream content,
        string contentType,
        CancellationToken ct = default);

    Task<byte[]?> ReadBytesAsync(string storageKey, CancellationToken ct = default);

    Task DeleteAsync(string storageKey, CancellationToken ct = default);

    string GetPresignedUrl(string storageKey, TimeSpan? ttl = null);
}
