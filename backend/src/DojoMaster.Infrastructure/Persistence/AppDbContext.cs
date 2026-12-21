using DojoMaster.Domain.Entities;
using DojoMaster.Services.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace DojoMaster.Infrastructure.Persistence;

public sealed class AppDbContext(
    DbContextOptions<AppDbContext> options,
    ITenantContext? tenantContext = null) : DbContext(options)
{
    private readonly ITenantContext? _tenantContext = tenantContext;
    private Guid? CurrentAcademyId => _tenantContext?.AcademyId;

    public DbSet<Academy> Academies => Set<Academy>();
    public DbSet<User> Users => Set<User>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<PasswordResetToken> PasswordResetTokens => Set<PasswordResetToken>();
    public DbSet<Modality> Modalities => Set<Modality>();
    public DbSet<Teacher> Teachers => Set<Teacher>();
    public DbSet<TeacherModality> TeacherModalities => Set<TeacherModality>();
    public DbSet<Student> Students => Set<Student>();
    public DbSet<StudentModality> StudentModalities => Set<StudentModality>();
    public DbSet<StudentTeacher> StudentTeachers => Set<StudentTeacher>();
    public DbSet<ParqForm> ParqForms => Set<ParqForm>();
    public DbSet<ComorbidityFlag> ComorbidityFlags => Set<ComorbidityFlag>();
    public DbSet<LgpdAuditLog> LgpdAuditLogs => Set<LgpdAuditLog>();
    public DbSet<Plan> Plans => Set<Plan>();
    public DbSet<Subscription> Subscriptions => Set<Subscription>();
    public DbSet<Invoice> Invoices => Set<Invoice>();
    public DbSet<WebhookEvent> WebhookEvents => Set<WebhookEvent>();
    public DbSet<BillingNotificationRule> BillingNotificationRules => Set<BillingNotificationRule>();
    public DbSet<NotificationLog> NotificationLogs => Set<NotificationLog>();
    public DbSet<AcademyPaymentConfig> AcademyPaymentConfigs => Set<AcademyPaymentConfig>();
    public DbSet<PaymentConfigAuditLog> PaymentConfigAuditLogs => Set<PaymentConfigAuditLog>();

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

            entity.Property(a => a.IsActive)
                .HasDefaultValue(true);
        });

        modelBuilder.Entity<User>(entity =>
        {
            entity.HasKey(u => u.Id);

            entity.HasOne(u => u.Academy)
                .WithMany()
                .HasForeignKey(u => u.AcademyId)
                .IsRequired(false)
                .OnDelete(DeleteBehavior.Cascade);

            entity.Property(u => u.FullName)
                .HasMaxLength(200);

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
                .IsUnique()
                .HasFilter("\"AcademyId\" IS NOT NULL");

            entity.HasIndex(u => u.Email)
                .IsUnique()
                .HasFilter("\"AcademyId\" IS NULL");

            entity.HasIndex(u => new { u.AcademyId, u.Cpf })
                .IsUnique()
                .HasFilter("\"Cpf\" IS NOT NULL AND \"AcademyId\" IS NOT NULL");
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

        modelBuilder.Entity<PasswordResetToken>(entity =>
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

            entity.Property(t => t.TokenHash)
                .IsRequired()
                .HasMaxLength(128);

            entity.HasIndex(t => t.TokenHash)
                .IsUnique();

            entity.HasIndex(t => new { t.UserId, t.UsedAtUtc });

            entity.HasQueryFilter(t => CurrentAcademyId == null || t.AcademyId == CurrentAcademyId);
        });

        modelBuilder.Entity<AcademyPaymentConfig>(entity =>
        {
            entity.HasKey(c => c.Id);

            entity.HasOne(c => c.Academy)
                .WithMany()
                .HasForeignKey(c => c.AcademyId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.Property(c => c.Provider)
                .IsRequired()
                .HasMaxLength(32);

            entity.Property(c => c.Environment)
                .HasConversion<string>()
                .HasMaxLength(32);

            entity.Property(c => c.EncryptedApiKey)
                .IsRequired()
                .HasMaxLength(1024);

            entity.Property(c => c.ApiKeyLast4)
                .IsRequired()
                .HasMaxLength(16);

            entity.Property(c => c.EncryptedWebhookToken)
                .HasMaxLength(1024);

            entity.Property(c => c.WebhookTokenLast4)
                .HasMaxLength(16);

            entity.Property(c => c.ConnectedAccountName)
                .HasMaxLength(200);

            entity.Property(c => c.ConnectedAccountDocument)
                .HasMaxLength(64);

            entity.Property(c => c.ConnectedWalletId)
                .HasMaxLength(128);

            entity.HasIndex(c => c.AcademyId)
                .IsUnique();

            entity.HasQueryFilter(c => CurrentAcademyId == null || c.AcademyId == CurrentAcademyId);
        });

        modelBuilder.Entity<PaymentConfigAuditLog>(entity =>
        {
            entity.HasKey(l => l.Id);

            entity.HasOne(l => l.Academy)
                .WithMany()
                .HasForeignKey(l => l.AcademyId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.Property(l => l.Action)
                .IsRequired()
                .HasMaxLength(64);

            entity.Property(l => l.PreviousAccountSummary)
                .HasMaxLength(300);

            entity.Property(l => l.NewAccountSummary)
                .HasMaxLength(300);

            entity.HasIndex(l => new { l.AcademyId, l.CreatedAtUtc });

            entity.HasQueryFilter(l => CurrentAcademyId == null || l.AcademyId == CurrentAcademyId);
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

        modelBuilder.Entity<Student>(entity =>
        {
            entity.HasKey(s => s.Id);

            entity.HasOne(s => s.Academy)
                .WithMany()
                .HasForeignKey(s => s.AcademyId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(s => s.User)
                .WithMany()
                .HasForeignKey(s => s.UserId)
                .OnDelete(DeleteBehavior.SetNull);

            entity.HasOne(s => s.GuardianUser)
                .WithMany()
                .HasForeignKey(s => s.GuardianUserId)
                .OnDelete(DeleteBehavior.SetNull);

            entity.Property(s => s.FullName)
                .IsRequired()
                .HasMaxLength(200);

            entity.Property(s => s.Cpf)
                .HasMaxLength(14);

            entity.Property(s => s.Email)
                .HasMaxLength(256);

            entity.Property(s => s.Phone)
                .HasMaxLength(32);

            entity.Property(s => s.AvatarUrl)
                .HasMaxLength(500);

            entity.Property(s => s.OtherModalityName)
                .HasMaxLength(150);

            entity.Property(s => s.LgpdConsentVersion)
                .HasMaxLength(32);

            entity.Property(s => s.MedicalCertificateUrl)
                .HasMaxLength(500);

            entity.Property(s => s.WaiverIp)
                .HasMaxLength(64);

            entity.Property(s => s.WaiverStudentSignatureUrl)
                .HasMaxLength(500);

            entity.Property(s => s.WaiverGuardianSignatureUrl)
                .HasMaxLength(500);

            entity.Property(s => s.Sex)
                .HasConversion<string>()
                .HasMaxLength(16);

            entity.Property(s => s.PlanType)
                .HasConversion<string>()
                .HasMaxLength(32);

            entity.Property(s => s.PaymentMethod)
                .HasConversion<string>()
                .HasMaxLength(32);

            entity.Property(s => s.Status)
                .HasConversion<string>()
                .HasMaxLength(32);

            entity.Property(s => s.MedicalCertificateStatus)
                .HasConversion<string>()
                .HasMaxLength(32);

            entity.HasIndex(s => new { s.AcademyId, s.Cpf })
                .IsUnique()
                .HasFilter("\"Cpf\" IS NOT NULL");

            entity.HasQueryFilter(s => CurrentAcademyId == null || s.AcademyId == CurrentAcademyId);
        });

        modelBuilder.Entity<StudentModality>(entity =>
        {
            entity.HasKey(sm => new { sm.StudentId, sm.ModalityId });

            entity.HasOne(sm => sm.Student)
                .WithMany(s => s.StudentModalities)
                .HasForeignKey(sm => sm.StudentId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(sm => sm.Modality)
                .WithMany()
                .HasForeignKey(sm => sm.ModalityId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasQueryFilter(sm => CurrentAcademyId == null || sm.Student!.AcademyId == CurrentAcademyId);
        });

        modelBuilder.Entity<StudentTeacher>(entity =>
        {
            entity.HasKey(st => new { st.StudentId, st.TeacherId });

            entity.HasOne(st => st.Student)
                .WithMany(s => s.StudentTeachers)
                .HasForeignKey(st => st.StudentId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(st => st.Teacher)
                .WithMany()
                .HasForeignKey(st => st.TeacherId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasQueryFilter(st => CurrentAcademyId == null || st.Student!.AcademyId == CurrentAcademyId);
        });

        modelBuilder.Entity<ParqForm>(entity =>
        {
            entity.HasKey(p => p.Id);

            entity.HasOne(p => p.Academy)
                .WithMany()
                .HasForeignKey(p => p.AcademyId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(p => p.Student)
                .WithMany(s => s.ParqForms)
                .HasForeignKey(p => p.StudentId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.Property(p => p.Location)
                .HasMaxLength(200);

            entity.HasQueryFilter(p => CurrentAcademyId == null || p.AcademyId == CurrentAcademyId);
        });

        modelBuilder.Entity<ComorbidityFlag>(entity =>
        {
            entity.HasKey(c => c.Id);

            entity.HasOne(c => c.Academy)
                .WithMany()
                .HasForeignKey(c => c.AcademyId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(c => c.Student)
                .WithMany(s => s.ComorbidityFlags)
                .HasForeignKey(c => c.StudentId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(c => c.CreatedByUser)
                .WithMany()
                .HasForeignKey(c => c.CreatedByUserId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.Property(c => c.Title)
                .IsRequired()
                .HasMaxLength(150);

            entity.Property(c => c.Description)
                .HasMaxLength(1000);

            entity.Property(c => c.Severity)
                .HasConversion<string>()
                .HasMaxLength(32);

            entity.Property(c => c.IsActive)
                .HasDefaultValue(true);

            entity.HasQueryFilter(c => CurrentAcademyId == null || c.AcademyId == CurrentAcademyId);
        });

        modelBuilder.Entity<LgpdAuditLog>(entity =>
        {
            entity.HasKey(l => l.Id);

            entity.HasOne(l => l.Academy)
                .WithMany()
                .HasForeignKey(l => l.AcademyId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.Property(l => l.Action)
                .HasConversion<string>()
                .HasMaxLength(64);

            entity.Property(l => l.PerformedByRole)
                .IsRequired()
                .HasMaxLength(64);

            entity.HasIndex(l => new { l.AcademyId, l.SubjectStudentId });

            entity.HasQueryFilter(l => CurrentAcademyId == null || l.AcademyId == CurrentAcademyId);
        });

        modelBuilder.Entity<Plan>(entity =>
        {
            entity.HasKey(p => p.Id);

            entity.HasOne(p => p.Academy)
                .WithMany()
                .HasForeignKey(p => p.AcademyId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.Property(p => p.Name)
                .IsRequired()
                .HasMaxLength(150);

            entity.Property(p => p.PlanType)
                .HasConversion<string>()
                .HasMaxLength(32);

            entity.Property(p => p.FinePercent)
                .HasPrecision(5, 2)
                .HasDefaultValue(2.0m);

            entity.Property(p => p.InterestPercentMonth)
                .HasPrecision(5, 2)
                .HasDefaultValue(1.0m);

            entity.Property(p => p.IsActive)
                .HasDefaultValue(true);

            entity.HasQueryFilter(p => CurrentAcademyId == null || p.AcademyId == CurrentAcademyId);
        });

        modelBuilder.Entity<Subscription>(entity =>
        {
            entity.HasKey(s => s.Id);

            entity.HasOne(s => s.Academy)
                .WithMany()
                .HasForeignKey(s => s.AcademyId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(s => s.Student)
                .WithMany()
                .HasForeignKey(s => s.StudentId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(s => s.Plan)
                .WithMany()
                .HasForeignKey(s => s.PlanId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.Property(s => s.PaymentMethod)
                .HasConversion<string>()
                .HasMaxLength(32);

            entity.Property(s => s.ExternalSubscriptionId)
                .HasMaxLength(150);

            entity.Property(s => s.FinePercent)
                .HasPrecision(5, 2);

            entity.Property(s => s.InterestPercentMonth)
                .HasPrecision(5, 2);

            entity.Property(s => s.Status)
                .HasConversion<string>()
                .HasMaxLength(32);

            entity.HasQueryFilter(s => CurrentAcademyId == null || s.AcademyId == CurrentAcademyId);
        });

        modelBuilder.Entity<Invoice>(entity =>
        {
            entity.HasKey(i => i.Id);

            entity.HasOne(i => i.Academy)
                .WithMany()
                .HasForeignKey(i => i.AcademyId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(i => i.Student)
                .WithMany()
                .HasForeignKey(i => i.StudentId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(i => i.Subscription)
                .WithMany(s => s.Invoices)
                .HasForeignKey(i => i.SubscriptionId)
                .OnDelete(DeleteBehavior.SetNull);

            entity.Property(i => i.ExternalChargeId)
                .HasMaxLength(150);

            entity.Property(i => i.Status)
                .HasConversion<string>()
                .HasMaxLength(32);

            entity.Property(i => i.BoletoUrl)
                .HasMaxLength(500);

            entity.Property(i => i.BoletoBarcode)
                .HasMaxLength(200);

            entity.Property(i => i.PixCopyPaste)
                .HasMaxLength(1000);

            entity.Property(i => i.ManualPaymentMethod)
                .HasMaxLength(64);

            entity.Property(i => i.CanceledReason)
                .HasMaxLength(300);

            entity.HasIndex(i => new { i.AcademyId, i.ExternalChargeId });

            entity.HasQueryFilter(i => CurrentAcademyId == null || i.AcademyId == CurrentAcademyId);
        });

        modelBuilder.Entity<WebhookEvent>(entity =>
        {
            entity.HasKey(w => w.Id);

            entity.Property(w => w.Provider)
                .IsRequired()
                .HasMaxLength(50);

            entity.Property(w => w.ExternalEventId)
                .IsRequired()
                .HasMaxLength(150);

            entity.Property(w => w.EventType)
                .IsRequired()
                .HasMaxLength(100);

            entity.HasIndex(w => new { w.Provider, w.ExternalEventId })
                .IsUnique();
        });

        modelBuilder.Entity<BillingNotificationRule>(entity =>
        {
            entity.HasKey(r => r.Id);

            entity.HasOne(r => r.Academy)
                .WithMany()
                .HasForeignKey(r => r.AcademyId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.Property(r => r.TriggerType)
                .HasConversion<string>()
                .HasMaxLength(32);

            entity.Property(r => r.TemplateName)
                .IsRequired()
                .HasMaxLength(120);

            entity.Property(r => r.IsActive)
                .HasDefaultValue(true);

            entity.HasIndex(r => new { r.AcademyId, r.TriggerType })
                .IsUnique();

            entity.HasQueryFilter(r => CurrentAcademyId == null || r.AcademyId == CurrentAcademyId);
        });

        modelBuilder.Entity<NotificationLog>(entity =>
        {
            entity.HasKey(n => n.Id);

            entity.HasOne(n => n.Academy)
                .WithMany()
                .HasForeignKey(n => n.AcademyId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(n => n.Invoice)
                .WithMany()
                .HasForeignKey(n => n.InvoiceId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.Property(n => n.RecipientPhone)
                .IsRequired()
                .HasMaxLength(32);

            entity.Property(n => n.TriggerType)
                .HasConversion<string>()
                .HasMaxLength(32);

            entity.Property(n => n.ExternalMessageId)
                .HasMaxLength(150);

            entity.Property(n => n.Status)
                .HasConversion<string>()
                .HasMaxLength(32);

            entity.Property(n => n.ErrorMessage)
                .HasMaxLength(500);

            entity.HasIndex(n => new { n.InvoiceId, n.TriggerType });
            entity.HasIndex(n => n.ExternalMessageId);

            entity.HasQueryFilter(n => CurrentAcademyId == null || n.AcademyId == CurrentAcademyId);
        });
    }
}
