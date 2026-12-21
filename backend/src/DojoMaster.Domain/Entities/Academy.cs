namespace DojoMaster.Domain.Entities;

public sealed class Academy
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = string.Empty;
    public string Slug { get; set; } = string.Empty;
    public string? AddressDisplay { get; set; }
    public string? LogoUrl { get; set; }
    public string? IconUrl { get; set; }
    public string? WatermarkUrl { get; set; }
    public string? BannerUrl { get; set; }
    public string PrimaryColor { get; set; } = "#B91C1C";
    public string SecondaryColor { get; set; } = "#1E293B";
    public int DefaultRetentionDays { get; set; } = 1825;
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}
