using DojoMaster.Api.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace DojoMaster.Api.Data;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Academy> Academies => Set<Academy>();
    public DbSet<User> Users => Set<User>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();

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

        modelBuilder.Entity<User>(entity =>
        {
            entity.HasKey(u => u.Id);

            entity.HasOne(u => u.Academy)
                .WithMany()
                .HasForeignKey(u => u.AcademyId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.Property(u => u.Email)
                .IsRequired()
                .HasMaxLength(256);

            entity.Property(u => u.Cpf)
                .HasMaxLength(14);

            entity.Property(u => u.Rg)
                .HasMaxLength(32);

            entity.Property(u => u.PhoneWhatsapp)
                .HasMaxLength(32);

            entity.Property(u => u.AvatarUrl)
                .HasMaxLength(500);

            entity.Property(u => u.PasswordHash)
                .IsRequired()
                .HasMaxLength(256);

            entity.Property(u => u.Role)
                .HasConversion<string>()
                .HasMaxLength(32);

            entity.HasIndex(u => new { u.AcademyId, u.Email })
                .IsUnique();

            entity.HasIndex(u => new { u.AcademyId, u.Cpf })
                .IsUnique()
                .HasFilter("\"Cpf\" IS NOT NULL");
        });

        modelBuilder.Entity<RefreshToken>(entity =>
        {
            entity.HasKey(rt => rt.Id);

            entity.HasOne(rt => rt.User)
                .WithMany()
                .HasForeignKey(rt => rt.UserId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.Property(rt => rt.TokenHash)
                .IsRequired()
                .HasMaxLength(128);

            entity.HasIndex(rt => rt.TokenHash)
                .IsUnique();
        });
    }
}
