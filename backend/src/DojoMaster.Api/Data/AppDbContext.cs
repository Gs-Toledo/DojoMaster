using DojoMaster.Api.Common;
using DojoMaster.Api.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace DojoMaster.Api.Data;

public sealed class AppDbContext(
    DbContextOptions<AppDbContext> options,
    ITenantContext? tenantContext = null) : DbContext(options)
{
    private readonly ITenantContext? _tenantContext = tenantContext;
    private Guid? CurrentAcademyId => _tenantContext?.AcademyId;

    public DbSet<Academy> Academies => Set<Academy>();
    public DbSet<User> Users => Set<User>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<Modality> Modalities => Set<Modality>();
    public DbSet<Teacher> Teachers => Set<Teacher>();
    public DbSet<TeacherModality> TeacherModalities => Set<TeacherModality>();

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

        modelBuilder.Entity<Modality>(entity =>
        {
            entity.HasKey(m => m.Id);

            entity.HasOne(m => m.Academy)
                .WithMany()
                .HasForeignKey(m => m.AcademyId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.Property(m => m.Name)
                .IsRequired()
                .HasMaxLength(100);

            entity.HasIndex(m => new { m.AcademyId, m.Name })
                .IsUnique();

            entity.HasQueryFilter(m => CurrentAcademyId == null || m.AcademyId == CurrentAcademyId);
        });

        modelBuilder.Entity<Teacher>(entity =>
        {
            entity.HasKey(t => t.Id);

            entity.HasOne(t => t.Academy)
                .WithMany()
                .HasForeignKey(t => t.AcademyId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(t => t.User)
                .WithMany()
                .HasForeignKey(t => t.UserId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.Property(t => t.FullName)
                .IsRequired()
                .HasMaxLength(200);

            entity.HasIndex(t => new { t.AcademyId, t.UserId })
                .IsUnique();

            entity.HasQueryFilter(t => CurrentAcademyId == null || t.AcademyId == CurrentAcademyId);
        });

        modelBuilder.Entity<TeacherModality>(entity =>
        {
            entity.HasKey(tm => new { tm.TeacherId, tm.ModalityId });

            entity.HasOne(tm => tm.Teacher)
                .WithMany(t => t.TeacherModalities)
                .HasForeignKey(tm => tm.TeacherId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(tm => tm.Modality)
                .WithMany(m => m.TeacherModalities)
                .HasForeignKey(tm => tm.ModalityId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasQueryFilter(tm => CurrentAcademyId == null || tm.Teacher!.AcademyId == CurrentAcademyId);
        });
    }
}
