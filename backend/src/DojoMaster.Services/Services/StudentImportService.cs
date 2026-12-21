using System.Globalization;
using System.Security.Cryptography;
using DojoMaster.Domain.Entities;
using DojoMaster.Domain.Enums;
using DojoMaster.Services.Abstractions;
using DojoMaster.Services.Abstractions.Repositories;
using DojoMaster.Services.Common;
using DojoMaster.Services.DTOs;

namespace DojoMaster.Services.Services;

public interface IStudentImportService
{
    Task<ServiceResult<byte[]>> GenerateTemplateAsync(CancellationToken ct = default);

    Task<ServiceResult<StudentImportResultDto>> ImportAsync(
        Stream fileStream,
        string fileName,
        bool dryRun,
        CancellationToken ct = default);
}

public sealed class StudentImportService(
    ITenantContext tenantContext,
    IExcelWorkbookService excelWorkbookService,
    IModalityRepository modalityRepository,
    IPlanRepository planRepository,
    IUserRepository userRepository,
    IStudentRepository studentRepository,
    ISubscriptionService subscriptionService,
    IUnitOfWork unitOfWork) : IStudentImportService
{
    private static readonly string[] ExpectedHeaders =
    [
        "NomeCompleto",
        "CPF",
        "DataNascimento",
        "Sexo",
        "Email",
        "WhatsApp",
        "Modalidades",
        "Plano",
        "FormaPagamento",
        "DiaVencimento",
        "BolsistaOuIsento",
        "ResponsavelNome",
        "ResponsavelCPF",
        "ResponsavelEmail",
        "ResponsavelWhatsApp"
    ];

    public async Task<ServiceResult<byte[]>> GenerateTemplateAsync(CancellationToken ct = default)
    {
        if (tenantContext.AcademyId is null)
        {
            return ServiceResult<byte[]>.Forbidden();
        }

        var modalities = await modalityRepository.ListActiveOrderedNoTrackingAsync(ct);
        var plans = await planRepository.ListOrderedNoTrackingAsync(ct);

        var activeModalityNames = modalities.Select(m => m.Name).ToList();
        var activePlanNames = plans.Where(p => p.IsActive).Select(p => p.Name).ToList();

        var exampleModality = activeModalityNames.FirstOrDefault() ?? "Jiu-Jitsu";
        var examplePlan = activePlanNames.FirstOrDefault() ?? "Plano Mensal";

        var studentsSheetRows = new List<IReadOnlyList<string>>
        {
            ExpectedHeaders,
            new[]
            {
                "Exemplo Aluno Silva",
                "12345678901",
                "15/05/1995",
                "M",
                "exemplo.aluno@academia.com",
                "11999990000",
                exampleModality,
                examplePlan,
                "Pix",
                "10",
                "Nao",
                "",
                "",
                "",
                ""
            }
        };

        var instructionsRows = new List<IReadOnlyList<string>>
        {
            new[] { "Coluna", "Regra / Valores Aceitos" },
            new[] { "NomeCompleto", "Obrigatório. Nome completo do aluno." },
            new[] { "CPF", "Opcional para menores. 11 dígitos (com ou sem pontuação)." },
            new[] { "DataNascimento", "Obrigatório. Formato DD/MM/AAAA ou AAAA-MM-DD." },
            new[] { "Sexo", "Obrigatório. M ou F." },
            new[] { "Email", "Recomendado para acesso ao portal. Único por academia." },
            new[] { "WhatsApp", "DDD + número (ex: 11999990000)." },
            new[] { "Modalidades", $"Separadas por vírgula. Ativas: {(activeModalityNames.Count > 0 ? string.Join(", ", activeModalityNames) : "Nenhuma cadastrada")}" },
            new[] { "Plano", $"Nome exato do plano ativo: {(activePlanNames.Count > 0 ? string.Join(", ", activePlanNames) : "Nenhum cadastrado")}" },
            new[] { "FormaPagamento", "Pix, BoletoBolix, PosCard ou Cash." },
            new[] { "DiaVencimento", "Número de 1 a 28." },
            new[] { "BolsistaOuIsento", "Sim ou Nao (se Sim, não gera assinatura/cobrança)." },
            new[] { "Responsavel*", "ResponsavelNome e ResponsavelEmail são obrigatórios para menores de 18 anos." }
        };

        var bytes = excelWorkbookService.BuildWorkbook(
        [
            new ExcelSheetData("Alunos", studentsSheetRows),
            new ExcelSheetData("Instrucoes", instructionsRows)
        ]);

        return ServiceResult<byte[]>.Ok(bytes);
    }

    public async Task<ServiceResult<StudentImportResultDto>> ImportAsync(
        Stream fileStream,
        string fileName,
        bool dryRun,
        CancellationToken ct = default)
    {
        if (tenantContext.AcademyId is not Guid academyId)
        {
            return ServiceResult<StudentImportResultDto>.Forbidden();
        }

        if (string.IsNullOrWhiteSpace(fileName)
            || !fileName.EndsWith(".xlsx", StringComparison.OrdinalIgnoreCase))
        {
            return ServiceResult<StudentImportResultDto>.BadRequest(
                "INVALID_EXCEL_FILE",
                "Envie um arquivo Excel válido no formato .xlsx.");
        }

        IReadOnlyList<IReadOnlyList<string>> rawRows;
        try
        {
            rawRows = excelWorkbookService.ReadFirstSheetRows(fileStream);
        }
        catch (InvalidDataException)
        {
            return ServiceResult<StudentImportResultDto>.BadRequest(
                "INVALID_EXCEL_FILE",
                "Não foi possível ler o arquivo .xlsx. Verifique se não está corrompido.");
        }

        if (rawRows.Count <= 1)
        {
            return ServiceResult<StudentImportResultDto>.BadRequest(
                "INVALID_EXCEL_FILE",
                "A planilha não contém linhas de alunos para importar.");
        }

        var modalities = await modalityRepository.ListActiveOrderedNoTrackingAsync(ct);
        var modalityByName = modalities.ToDictionary(m => m.Name.Trim(), m => m.Id, StringComparer.OrdinalIgnoreCase);

        var plans = await planRepository.ListOrderedNoTrackingAsync(ct);
        var planByName = plans
            .Where(p => p.IsActive)
            .ToDictionary(p => p.Name.Trim(), p => p, StringComparer.OrdinalIgnoreCase);

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var seenEmailsInFile = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var seenCpfsInFile = new HashSet<string>(StringComparer.Ordinal);

        var rowResults = new List<StudentImportRowResultDto>();
        var validCount = 0;
        var duplicateCount = 0;
        var errorCount = 0;
        var importedCount = 0;

        for (var i = 1; i < rawRows.Count; i++)
        {
            var row = rawRows[i];
            var rowNumber = i + 1;

            if (row.All(string.IsNullOrWhiteSpace))
            {
                continue;
            }

            var fullName = GetCell(row, 0);
            var rawCpf = GetCell(row, 1);
            var rawBirth = GetCell(row, 2);
            var rawSex = GetCell(row, 3);
            var rawEmail = GetCell(row, 4);
            var rawPhone = GetCell(row, 5);
            var rawModalities = GetCell(row, 6);
            var rawPlan = GetCell(row, 7);
            var rawPaymentMethod = GetCell(row, 8);
            var rawDueDay = GetCell(row, 9);
            var rawExempt = GetCell(row, 10);
            var guardianName = GetCell(row, 11);
            var guardianCpf = GetCell(row, 12);
            var guardianEmail = GetCell(row, 13);
            var guardianPhone = GetCell(row, 14);

            var errors = new List<string>();
            if (string.IsNullOrWhiteSpace(fullName))
            {
                errors.Add("NomeCompleto é obrigatório.");
            }

            var normalizedCpf = EnrollmentService.NormalizeCpf(rawCpf);
            if (!string.IsNullOrWhiteSpace(rawCpf) && (normalizedCpf is null || normalizedCpf.Length != 11))
            {
                errors.Add("CPF deve conter 11 dígitos.");
            }

            if (!TryParseBirthDate(rawBirth, out var birthDate))
            {
                errors.Add("DataNascimento inválida (use DD/MM/AAAA ou AAAA-MM-DD).");
            }

            if (!TryParseSex(rawSex, out var sex))
            {
                errors.Add("Sexo inválido (use M ou F).");
            }

            var normalizedEmail = EnrollmentService.NormalizeEmail(PasswordPolicy.Sanitize(rawEmail));
            if (normalizedEmail is not null && !normalizedEmail.Contains('@'))
            {
                errors.Add("Email inválido.");
            }

            var isMinor = birthDate != default && ComputeAge(birthDate, today) < 18;
            if (isMinor)
            {
                if (string.IsNullOrWhiteSpace(guardianName))
                {
                    errors.Add("ResponsavelNome é obrigatório para menores de 18 anos.");
                }

                var normGuardianEmail = EnrollmentService.NormalizeEmail(PasswordPolicy.Sanitize(guardianEmail));
                if (string.IsNullOrWhiteSpace(normGuardianEmail) || !normGuardianEmail.Contains('@'))
                {
                    errors.Add("ResponsavelEmail válido é obrigatório para menores de 18 anos.");
                }
            }

            var resolvedModalityIds = new List<Guid>();
            if (!string.IsNullOrWhiteSpace(rawModalities))
            {
                foreach (var modName in rawModalities.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                {
                    if (modalityByName.TryGetValue(modName, out var modId))
                    {
                        resolvedModalityIds.Add(modId);
                    }
                    else
                    {
                        errors.Add($"Modalidade não encontrada: '{modName}'.");
                    }
                }
            }

            Plan? resolvedPlan = null;
            if (!string.IsNullOrWhiteSpace(rawPlan))
            {
                if (!planByName.TryGetValue(rawPlan.Trim(), out resolvedPlan))
                {
                    errors.Add($"Plano ativo não encontrado: '{rawPlan}'.");
                }
            }

            var paymentMethod = PaymentMethodPreference.Pix;
            if (!string.IsNullOrWhiteSpace(rawPaymentMethod))
            {
                if (!Enum.TryParse<PaymentMethodPreference>(rawPaymentMethod.Trim(), ignoreCase: true, out paymentMethod)
                    || !Enum.IsDefined(paymentMethod)
                    || paymentMethod == PaymentMethodPreference.CreditCardRecurring)
                {
                    errors.Add($"FormaPagamento inválida: '{rawPaymentMethod}'.");
                }
            }

            var dueDay = 10;
            if (!string.IsNullOrWhiteSpace(rawDueDay))
            {
                if (!int.TryParse(rawDueDay.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out dueDay)
                    || dueDay is < 1 or > 28)
                {
                    errors.Add("DiaVencimento deve estar entre 1 e 28.");
                }
            }

            var isExempt = ParseYesNo(rawExempt);

            if (errors.Count > 0)
            {
                errorCount++;
                rowResults.Add(new StudentImportRowResultDto(
                    rowNumber,
                    fullName,
                    normalizedEmail,
                    normalizedCpf,
                    "Error",
                    errors));
                continue;
            }

            // Duplicate check: both in-file and in-DB
            var isDuplicate = false;
            if (normalizedCpf is not null)
            {
                if (!seenCpfsInFile.Add(normalizedCpf)
                    || await studentRepository.ExistsByAcademyAndCpfIgnoreFiltersAsync(academyId, normalizedCpf, ct))
                {
                    isDuplicate = true;
                }
            }

            if (!isDuplicate && normalizedEmail is not null)
            {
                if (!seenEmailsInFile.Add(normalizedEmail)
                    || await userRepository.ExistsByEmailAsync(academyId, normalizedEmail, ct))
                {
                    isDuplicate = true;
                }
            }

            if (isDuplicate)
            {
                duplicateCount++;
                rowResults.Add(new StudentImportRowResultDto(
                    rowNumber,
                    fullName,
                    normalizedEmail,
                    normalizedCpf,
                    "Duplicate",
                    ["Aluno com CPF ou e-mail já cadastrado (ou duplicado na planilha)."]));
                continue;
            }

            validCount++;
            if (dryRun)
            {
                rowResults.Add(new StudentImportRowResultDto(
                    rowNumber,
                    fullName,
                    normalizedEmail,
                    normalizedCpf,
                    "Valid",
                    []));
                continue;
            }

            // Persist student (+ optional user + guardian user + modalities + subscription)
            User? studentUser = null;
            User? guardianUser = null;
            string? tempPassword = null;

            if (isMinor)
            {
                var normGuardianEmail = EnrollmentService.NormalizeEmail(PasswordPolicy.Sanitize(guardianEmail))!;
                var normGuardianCpf = EnrollmentService.NormalizeCpf(guardianCpf);
                var existingGuardians = await userRepository.FindByEmailOrCpfIgnoreFiltersAsync(
                    academyId,
                    normGuardianEmail,
                    normGuardianCpf,
                    ct);
                guardianUser = existingGuardians.FirstOrDefault();
                if (guardianUser is null)
                {
                    tempPassword = GenerateTemporaryPassword();
                    guardianUser = new User
                    {
                        Id = Guid.NewGuid(),
                        AcademyId = academyId,
                        FullName = PasswordPolicy.Sanitize(guardianName),
                        Email = normGuardianEmail,
                        Cpf = normGuardianCpf,
                        PhoneWhatsapp = string.IsNullOrWhiteSpace(guardianPhone) ? null : PasswordPolicy.Sanitize(guardianPhone),
                        PasswordHash = BCrypt.Net.BCrypt.HashPassword(tempPassword),
                        Role = UserRole.Member,
                        IsActive = true,
                        MustChangePassword = true,
                        CreatedAtUtc = DateTime.UtcNow
                    };
                    userRepository.Add(guardianUser);
                }
            }
            else if (normalizedEmail is not null)
            {
                tempPassword = GenerateTemporaryPassword();
                studentUser = new User
                {
                    Id = Guid.NewGuid(),
                    AcademyId = academyId,
                    FullName = fullName,
                    Email = normalizedEmail,
                    Cpf = normalizedCpf,
                    PhoneWhatsapp = string.IsNullOrWhiteSpace(rawPhone) ? null : PasswordPolicy.Sanitize(rawPhone),
                    PasswordHash = BCrypt.Net.BCrypt.HashPassword(tempPassword),
                    Role = UserRole.Member,
                    IsActive = true,
                    MustChangePassword = true,
                    CreatedAtUtc = DateTime.UtcNow
                };
                userRepository.Add(studentUser);
            }

            var student = new Student
            {
                Id = Guid.NewGuid(),
                AcademyId = academyId,
                UserId = studentUser?.Id,
                GuardianUserId = guardianUser?.Id,
                FullName = fullName,
                Cpf = normalizedCpf,
                BirthDate = birthDate,
                Sex = sex,
                Email = normalizedEmail,
                Phone = string.IsNullOrWhiteSpace(rawPhone) ? null : PasswordPolicy.Sanitize(rawPhone),
                EnrollmentDate = today,
                PaymentMethod = paymentMethod,
                Status = StudentStatus.Active,
                IsExempt = isExempt,
                LegacyPaperSigned = true,
                CreatedAtUtc = DateTime.UtcNow
            };

            foreach (var modId in resolvedModalityIds.Distinct())
            {
                student.StudentModalities.Add(new StudentModality
                {
                    StudentId = student.Id,
                    ModalityId = modId
                });
            }

            studentRepository.Add(student);
            await unitOfWork.SaveChangesAsync(ct);

            if (!isExempt && resolvedPlan is not null)
            {
                await subscriptionService.CreateAsync(
                    new CreateSubscriptionRequest(
                        student.Id,
                        resolvedPlan.Id,
                        paymentMethod,
                        0,
                        dueDay,
                        null,
                        null),
                    ct);
            }

            importedCount++;
            rowResults.Add(new StudentImportRowResultDto(
                rowNumber,
                fullName,
                normalizedEmail,
                normalizedCpf,
                "Imported",
                [],
                tempPassword));
        }

        return ServiceResult<StudentImportResultDto>.Ok(
            new StudentImportResultDto(
                dryRun,
                rowResults.Count,
                validCount,
                duplicateCount,
                errorCount,
                importedCount,
                rowResults));
    }

    private static string GetCell(IReadOnlyList<string> row, int index) =>
        index < row.Count ? PasswordPolicy.Sanitize(row[index]) : string.Empty;

    private static bool TryParseSex(string raw, out Sex sex)
    {
        var upper = raw.Trim().ToUpperInvariant();
        if (upper is "M" or "MASCULINO")
        {
            sex = Sex.M;
            return true;
        }

        if (upper is "F" or "FEMININO")
        {
            sex = Sex.F;
            return true;
        }

        sex = default;
        return false;
    }

    private static bool TryParseBirthDate(string raw, out DateOnly date)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            date = default;
            return false;
        }

        var trimmed = raw.Trim();
        if (DateOnly.TryParseExact(trimmed, ["dd/MM/yyyy", "yyyy-MM-dd", "d/M/yyyy"], CultureInfo.InvariantCulture, DateTimeStyles.None, out date))
        {
            return true;
        }

        // Excel serial date (days since 1899-12-30)
        if (double.TryParse(trimmed, NumberStyles.Float, CultureInfo.InvariantCulture, out var serial)
            && serial is > 1 and < 100000)
        {
            date = DateOnly.FromDateTime(new DateTime(1899, 12, 30).AddDays(serial));
            return true;
        }

        date = default;
        return false;
    }

    private static int ComputeAge(DateOnly birthDate, DateOnly today)
    {
        var age = today.Year - birthDate.Year;
        if (birthDate > today.AddYears(-age))
        {
            age--;
        }

        return age;
    }

    private static bool ParseYesNo(string raw)
    {
        var normalized = raw.Trim().ToLowerInvariant();
        return normalized is "sim" or "s" or "yes" or "true" or "1";
    }

    private static string GenerateTemporaryPassword()
    {
        const string letters = "ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnpqrstuvwxyz";
        const string digits = "23456789";
        Span<char> chars = stackalloc char[10];
        for (var i = 0; i < 6; i++)
        {
            chars[i] = letters[RandomNumberGenerator.GetInt32(letters.Length)];
        }

        for (var i = 6; i < 10; i++)
        {
            chars[i] = digits[RandomNumberGenerator.GetInt32(digits.Length)];
        }

        return new string(chars);
    }
}
