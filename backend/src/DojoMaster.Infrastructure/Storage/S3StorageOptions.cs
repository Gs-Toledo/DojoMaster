namespace DojoMaster.Infrastructure.Storage;

public sealed class S3StorageOptions
{
    public const string SectionName = "Storage:S3";

    public string Endpoint { get; set; } = string.Empty;
    public string BucketName { get; set; } = string.Empty;
    public string Region { get; set; } = "auto";
    public string AccessKeyId { get; set; } = string.Empty;
    public string SecretAccessKey { get; set; } = string.Empty;
    public bool ForcePathStyle { get; set; } = true;
    public string? PublicBaseUrl { get; set; }
    public int DefaultPresignedTtlSeconds { get; set; } = 900;
}
