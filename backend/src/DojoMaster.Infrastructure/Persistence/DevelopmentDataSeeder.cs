using DojoMaster.Domain.Entities;
using DojoMaster.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace DojoMaster.Infrastructure.Persistence;

public static class DevelopmentDataSeeder
{
    public const string DefaultAcademySlug = "ct-michael-queixo";

    public static async Task SeedAsync(AppDbContext db, CancellationToken ct = default)
    {
        if (!db.Database.IsNpgsql())
        {
            return;
        }

        await db.Database.MigrateAsync(ct);

        var existingAcademy = await db.Academies
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(a => a.Slug == DefaultAcademySlug, ct);

        if (existingAcademy is not null)
        {
            return;
        }

        var academy = new Academy
        {
            Name = "CT Michael Queixo JJ",
            Slug = DefaultAcademySlug,
            AddressDisplay = "Rua das Artes Marciais, 100 - Niterói/RJ",
            PrimaryColor = "#B91C1C",
            SecondaryColor = "#1E293B"
        };
        db.Academies.Add(academy);

        var jiuJitsu = new Modality { AcademyId = academy.Id, Name = "Jiu-Jitsu", IsActive = true };
        var muayThai = new Modality { AcademyId = academy.Id, Name = "Muay Thai", IsActive = true };
        var boxe = new Modality { AcademyId = academy.Id, Name = "Boxe", IsActive = true };
        var funcional = new Modality { AcademyId = academy.Id, Name = "Funcional", IsActive = true };
        db.Modalities.AddRange(jiuJitsu, muayThai, boxe, funcional);

        var adminUser = new User
        {
            AcademyId = academy.Id,
            FullName = "Admin DojoMaster",
            Email = "admin@dojomaster.local",
            Cpf = "11111111111",
            PhoneWhatsapp = "5521999990001",
            PasswordHash = BCrypt.Net.BCrypt.HashPassword("Admin@123"),
            Role = UserRole.Admin,
            IsActive = true
        };

        var teacherUser = new User
        {
            AcademyId = academy.Id,
            FullName = "Prof. Michael Queixo",
            Email = "professor@dojomaster.local",
            Cpf = "22222222222",
            PhoneWhatsapp = "5521999990002",
            PasswordHash = BCrypt.Net.BCrypt.HashPassword("Prof@123"),
            Role = UserRole.Teacher,
            IsActive = true
        };

        var memberUser = new User
        {
            AcademyId = academy.Id,
            FullName = "Carlos Silva",
            Email = "aluno@dojomaster.local",
            Cpf = "33333333333",
            PhoneWhatsapp = "5521999990003",
            PasswordHash = BCrypt.Net.BCrypt.HashPassword("Aluno@123"),
            Role = UserRole.Member,
            IsActive = true
        };

        db.Users.AddRange(adminUser, teacherUser, memberUser);

        var teacher = new Teacher
        {
            AcademyId = academy.Id,
            UserId = teacherUser.Id,
            FullName = teacherUser.FullName!,
            IsActive = true
        };
        db.Teachers.Add(teacher);
        db.TeacherModalities.AddRange(
            new TeacherModality { TeacherId = teacher.Id, ModalityId = jiuJitsu.Id },
            new TeacherModality { TeacherId = teacher.Id, ModalityId = muayThai.Id }
        );

        var adultStudent = new Student
        {
            AcademyId = academy.Id,
            UserId = memberUser.Id,
            FullName = "Carlos Silva",
            Cpf = "33333333333",
            BirthDate = new DateOnly(1992, 5, 14),
            Sex = Sex.M,
            Email = memberUser.Email,
            Phone = memberUser.PhoneWhatsapp,
            PlanType = PlanType.Mensal,
            PaymentMethod = PaymentMethodPreference.Pix,
            Status = StudentStatus.Active,
            MedicalCertificateStatus = MedicalCertificateStatus.NotRequired,
            WaiverAcceptedAtUtc = DateTime.UtcNow
        };

        var minorDependent = new Student
        {
            AcademyId = academy.Id,
            GuardianUserId = memberUser.Id,
            FullName = "Lucas Silva (Kids)",
            BirthDate = new DateOnly(2015, 8, 22),
            Sex = Sex.M,
            Email = memberUser.Email,
            Phone = memberUser.PhoneWhatsapp,
            PlanType = PlanType.Mensal,
            PaymentMethod = PaymentMethodPreference.BoletoBolix,
            Status = StudentStatus.Active,
            MedicalCertificateStatus = MedicalCertificateStatus.PendingUpload,
            WaiverAcceptedAtUtc = DateTime.UtcNow
        };

        db.Students.AddRange(adultStudent, minorDependent);

        db.StudentModalities.AddRange(
            new StudentModality { StudentId = adultStudent.Id, ModalityId = jiuJitsu.Id },
            new StudentModality { StudentId = adultStudent.Id, ModalityId = muayThai.Id },
            new StudentModality { StudentId = minorDependent.Id, ModalityId = jiuJitsu.Id }
        );

        db.StudentTeachers.AddRange(
            new StudentTeacher { StudentId = adultStudent.Id, TeacherId = teacher.Id },
            new StudentTeacher { StudentId = minorDependent.Id, TeacherId = teacher.Id }
        );

        db.ComorbidityFlags.Add(new ComorbidityFlag
        {
            AcademyId = academy.Id,
            StudentId = adultStudent.Id,
            CreatedByUserId = teacherUser.Id,
            Title = "Asma leve induzida por exercício",
            Description = "Manter bombinha acessível durante treinos intensos de sparring.",
            Severity = ComorbiditySeverity.Attention,
            IsActive = true
        });

        var plan = new Plan
        {
            AcademyId = academy.Id,
            Name = "Plano Mensal Multi-Modalidade",
            PlanType = PlanType.Mensal,
            AmountCents = 19900,
            FinePercent = 2.0m,
            InterestPercentMonth = 1.0m,
            IsActive = true
        };
        db.Plans.Add(plan);

        var subscription = new Subscription
        {
            AcademyId = academy.Id,
            StudentId = adultStudent.Id,
            PlanId = plan.Id,
            PaymentMethod = PaymentMethodPreference.Pix,
            AmountCents = plan.AmountCents,
            DiscountCents = 0,
            DueDay = 10,
            FinePercent = plan.FinePercent,
            InterestPercentMonth = plan.InterestPercentMonth,
            Status = SubscriptionStatus.Active
        };
        db.Subscriptions.Add(subscription);

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        db.Invoices.AddRange(
            new Invoice
            {
                AcademyId = academy.Id,
                SubscriptionId = subscription.Id,
                StudentId = adultStudent.Id,
                AmountCents = 19900,
                DueDate = today.AddDays(5),
                Status = InvoiceStatus.Pending,
                PixCopyPaste = "00020126580014BR.GOV.BCB.PIX0136dojomaster-demo-pix-key-00015204000053039865406199.005802BR5921CT MICHAEL QUEIXO JJ6007NITEROI62070503***6304ABCD",
                BoletoBarcode = "23793.38128 60000.000003 00000.000400 1 99990000019900",
                BoletoUrl = "https://sandbox.asaas.com/b/pdf/demo-boleto-dojomaster"
            },
            new Invoice
            {
                AcademyId = academy.Id,
                StudentId = minorDependent.Id,
                AmountCents = 14900,
                DueDate = today.AddDays(-2),
                Status = InvoiceStatus.Overdue,
                PixCopyPaste = "00020126580014BR.GOV.BCB.PIX0136dojomaster-demo-pix-key-00025204000053039865406149.005802BR5921CT MICHAEL QUEIXO JJ6007NITEROI62070503***6304EFGH",
                BoletoBarcode = "23793.38128 60000.000004 00000.000400 1 99990000014900",
                BoletoUrl = "https://sandbox.asaas.com/b/pdf/demo-boleto-kids"
            }
        );

        await db.SaveChangesAsync(ct);
    }
}
