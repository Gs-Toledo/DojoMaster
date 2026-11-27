using DojoMaster.Api.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace DojoMaster.Api.Data;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Academy> Academies => Set<Academy>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<Academy>(entity =>
        {
            entity.HasKey(a => a.Id);

            entity.Property(a => a.Name)
                .IsRequired()
                .HasMaxLength(200);

            entity.Property(a => a.Slug)
                .IsRequired()
                .HasMaxLength(120);

            entity.HasIndex(a => a.Slug)
                .IsUnique();

            entity.Property(a => a.AddressDisplay)
                .HasMaxLength(300);

            entity.Property(a => a.LogoUrl)
                .HasMaxLength(500);

            entity.Property(a => a.IconUrl)
                .HasMaxLength(500);

            entity.Property(a => a.WatermarkUrl)
                .HasMaxLength(500);

            entity.Property(a => a.BannerUrl)
                .HasMaxLength(500);

            entity.Property(a => a.PrimaryColor)
                .IsRequired()
                .HasMaxLength(32)
                .HasDefaultValue("#B91C1C");

            entity.Property(a => a.SecondaryColor)
                .IsRequired()
                .HasMaxLength(32)
                .HasDefaultValue("#1E293B");

            entity.Property(a => a.DefaultRetentionDays)
                .HasDefaultValue(1825);
        });
    }
}
