# DojoMaster — Backend Core (.NET 9 + PostgreSQL) Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Build the .NET 9 + PostgreSQL core backend for **DojoMaster** (v1): academy white-label branding, JWT/RBAC auth, complete 4-page student registration + PAR-Q + Lei RJ 6765/2014 medical certificate workflow, 1:N family/guardian model, comorbidities, official 4-page PDF generation, and LGPD deletion/retention compliance.

**Architecture:** Modular monolith in ASP.NET Core Web API organized by vertical feature slices (`Features/Academies`, `Features/Auth`, `Features/Teachers`, `Features/Students`, `Features/Comorbidities`, `Features/Pdf`, `Features/Lgpd`) over EF Core 9 + PostgreSQL 17 (`Npgsql`) with logical multi-tenancy (`academy_id` global query filters). Object storage (`IFileStorage`) and PDF generation (`IEnrollmentPdfGenerator` via QuestPDF) are abstracted behind interfaces so tests run fast and deterministically.

**Tech Stack:** .NET 9 (SDK 9.0), ASP.NET Core Minimal APIs, Entity Framework Core 9 + Npgsql (PostgreSQL 17), QuestPDF, BCrypt.Net-Next, System.IdentityModel.Tokens.Jwt, xUnit + WebApplicationFactory.

**Spec:** `docs/superpowers/specs/2026-11-27-dojo-master-srs.md`

## Global Constraints

- **Language & i18n-ready (RNF-02):** All user-facing copy in PDF/default seeds is in `pt-BR`; API error responses return machine-readable error codes (`errorCode`, e.g., `MINOR_GUARDIAN_REQUIRED`, `ACTIVE_ENROLLMENT_DELETE_BLOCKED`) so Web/Mobile translate via locale keys (`pt-BR.json`, future `en-US.json`).
- **Logical Multi-Tenancy (RF-04):** Every tenant-owned entity carries `AcademyId` (`Guid`) and is enforced by EF Core query filters + JWT `academy_id` claim; no cross-tenant data leakage is permitted.
- **LGPD Sensitive Data (RNF-01, RF-23..RF-25):** PAR-Q answers, medical certificates, comorbidity flags, and signatures are sensitive personal data; all file access uses short-lived presigned URLs via `IFileStorage`, and `LGPD_AUDIT_LOGS` must never store PII.
- **No Unapproved Scope:** Billing gateway (Asaas/Efí), WhatsApp Cloud API bot, and Admin financial dashboards belong to **Plan 2**; graduations/belts belong to **v2**.

## Review Focus

1. **Minor enrollment without guardian (`RN-01`):** Submitting enrollment with `birth_date` yielding age `< 18` and `guardian == null` must fail with HTTP `400` and `errorCode = "MINOR_GUARDIAN_REQUIRED"` (pinned in Task 4).
2. **PAR-Q legal rule (`RN-02`):** Any `true` among the 8 PAR-Q answers must set `MedicalCertificateStatus.PendingUpload`; all 8 `false` must set `MedicalCertificateStatus.NotRequired` (pinned in Task 4).
3. **1:N Family identity without unique constraint collisions (`RF-06`):** One guardian `User` managing two minor siblings (no individual emails) AND also having their own adult `Student` profile must persist and query cleanly without CPF/email unique violations (pinned in Task 4).
4. **Cross-teacher / cross-tenant isolation (`RN-05`):** A `Teacher` requesting a student not assigned to them (or in another `AcademyId`) must receive HTTP `403` or `404` and zero leaked fields (pinned in Task 5).
5. **LGPD self-deletion guard & physical purge (`RN-06`, `RF-23`):** Requesting deletion while `Status == StudentStatus.Active` must fail with HTTP `409` (`ACTIVE_ENROLLMENT_DELETE_BLOCKED`); once `Inactive`, deletion must purge S3 files (`avatar`, `medical_certificate`, `signatures`), delete PAR-Q/comorbidities, anonymize PII, and record a PII-free `LgpdAuditLog` (pinned in Task 7).

---

## File Structure

```text
backend/
├── DojoMaster.sln
├── docker-compose.yml                          # Local PostgreSQL 16 + MinIO (S3-compatible)
├── src/DojoMaster.Api/
│   ├── DojoMaster.Api.csproj
│   ├── Program.cs                              # DI, Auth, EF Core, QuestPDF license, endpoints
│   ├── Common/
│   │   ├── ApiError.cs                         # Machine-readable error envelope (i18n-ready)
│   │   ├── TenantContext.cs                    # Resolves AcademyId & UserId from JWT
│   │   ├── Storage/IFileStorage.cs             # Put/Delete/GetPresignedUrl abstraction
│   │   └── Storage/LocalFileStorage.cs         # Dev/test implementation (S3 adapter added in deploy)
│   ├── Data/
│   │   ├── AppDbContext.cs                     # DbSets + multi-tenant global query filters
│   │   ├── Entities/
│   │   │   ├── Academy.cs
│   │   │   ├── User.cs
│   │   │   ├── Modality.cs
│   │   │   ├── Teacher.cs
│   │   │   ├── Student.cs
│   │   │   ├── ParqForm.cs
│   │   │   ├── ComorbidityFlag.cs
│   │   │   └── LgpdAuditLog.cs
│   │   └── Migrations/
│   ├── Features/
│   │   ├── Academies/AcademyEndpoints.cs       # Public branding + Admin tenant config (RF-26)
│   │   ├── Auth/
│   │   │   ├── JwtTokenService.cs              # Access + Refresh tokens (RF-01)
│   │   │   └── AuthEndpoints.cs                # /api/auth/login, /refresh, /me
│   │   ├── Teachers/TeacherEndpoints.cs        # CRUD teachers, modalities, student links (RF-02, RF-03)
│   │   ├── Students/
│   │   │   ├── AvatarResolver.cs               # Fallback avatar by Sex + AgeCategory (RF-27)
│   │   │   ├── EnrollmentService.cs            # Shared logic for Admin + Public enrollment (RF-05..RF-09)
│   │   │   ├── PublicEnrollmentEndpoints.cs    # POST /api/public/academies/{slug}/enroll
│   │   │   └── StudentEndpoints.cs             # Admin/Teacher/Member student queries & medical cert review
│   │   ├── Comorbidities/ComorbidityEndpoints.cs # Teacher/Admin health highlight flags (RF-11)
│   │   ├── Pdf/
│   │   │   ├── IEnrollmentPdfGenerator.cs
│   │   │   ├── OfficialEnrollmentPdfDocument.cs # QuestPDF 4-page layout matching official form (RF-10)
│   │   │   └── PdfEndpoints.cs                 # GET /api/students/{id}/enrollment-pdf
│   │   └── Lgpd/
│   │       ├── LgpdService.cs                  # Anonymization, file purge, JSON export (RF-23, RF-25)
│   │       ├── RetentionPurgeWorker.cs         # BackgroundService for inactive retention purge (RF-24)
│   │       └── LgpdEndpoints.cs                # POST /api/lgpd/students/{id}/delete, GET /export
└── tests/DojoMaster.Tests/
    ├── DojoMaster.Tests.csproj
    ├── Infrastructure/ApiTestFactory.cs        # WebApplicationFactory + isolated DB + fake storage
    ├── Academies/BrandingTests.cs
    ├── Auth/AuthAndRbacTests.cs
    ├── Teachers/TeacherAssignmentTests.cs
    ├── Students/EnrollmentAndFamilyTests.cs
    ├── Comorbidities/ComorbidityAndIsolationTests.cs
    ├── Pdf/EnrollmentPdfTests.cs
    └── Lgpd/LgpdDeletionAndRetentionTests.cs
```

---

### Task 1: Solution Scaffolding, PostgreSQL DbContext & Academy White-Label Branding (RF-04, RF-26)

**Files:**
- Create: `backend/DojoMaster.sln`
- Create: `backend/docker-compose.yml`
- Create: `backend/src/DojoMaster.Api/DojoMaster.Api.csproj`
- Create: `backend/src/DojoMaster.Api/Program.cs`
- Create: `backend/src/DojoMaster.Api/Common/ApiError.cs`
- Create: `backend/src/DojoMaster.Api/Common/TenantContext.cs`
- Create: `backend/src/DojoMaster.Api/Data/Entities/Academy.cs`
- Create: `backend/src/DojoMaster.Api/Data/AppDbContext.cs`
- Create: `backend/src/DojoMaster.Api/Features/Academies/AcademyEndpoints.cs`
- Create: `backend/tests/DojoMaster.Tests/DojoMaster.Tests.csproj`
- Create: `backend/tests/DojoMaster.Tests/Infrastructure/ApiTestFactory.cs`
- Create: `backend/tests/DojoMaster.Tests/Academies/BrandingTests.cs`

**Interfaces:**
- Produces:
  - `Academy` entity (`Id`, `Name`, `Slug`, `AddressDisplay`, `LogoUrl`, `IconUrl`, `WatermarkUrl`, `BannerUrl`, `PrimaryColor`, `SecondaryColor`, `DefaultRetentionDays`)
  - `ITenantContext` (`Guid? AcademyId`, `Guid? UserId`, `string? Role`)
  - `AppDbContext` with `DbSet<Academy>` and unique index on `Academy.Slug`
  - `GET /api/public/academies/{slug}/branding` -> `200 OK` (`AcademyBrandingDto`) or `404` (`ACADEMY_NOT_FOUND`)
  - `PUT /api/academies/me/branding` (Admin only, wired with Auth in Task 2)

- [ ] **Step 1: Scaffold solution, projects, docker-compose (PostgreSQL 16), and test factory**

Create `DojoMaster.sln`, `DojoMaster.Api` (referencing `Npgsql.EntityFrameworkCore.PostgreSQL`, `Microsoft.EntityFrameworkCore.Design`), and `DojoMaster.Tests` (referencing `xunit`, `Microsoft.AspNetCore.Mvc.Testing`, `Testcontainers.PostgreSql`).

- [ ] **Step 2: Write failing test for public tenant branding endpoint**

In `backend/tests/DojoMaster.Tests/Academies/BrandingTests.cs`:
```csharp
[Fact]
public async Task GetPublicBranding_ReturnsAcademyVisualIdentity_BySlug()
{
    var response = await _client.GetAsync("/api/public/academies/michael-queixo-jj/branding");
    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    var dto = await response.Content.ReadFromJsonAsync<AcademyBrandingDto>();
    Assert.Equal("CT Michael Queixo JJ", dto!.Name);
    Assert.Equal("#B91C1C", dto.PrimaryColor);
}

[Fact]
public async Task GetPublicBranding_Returns404WithErrorCode_WhenSlugUnknown()
{
    var response = await _client.GetAsync("/api/public/academies/does-not-exist/branding");
    Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    var err = await response.Content.ReadFromJsonAsync<ApiError>();
    Assert.Equal("ACADEMY_NOT_FOUND", err!.ErrorCode);
}
```

- [ ] **Step 3: Run test to verify it fails**

Run: `dotnet test backend/DojoMaster.sln --filter BrandingTests`
Expected: FAIL (endpoint/types not yet implemented).

- [ ] **Step 4: Implement `Academy`, `AppDbContext`, `ApiError`, `TenantContext`, and `AcademyEndpoints`**

Define `Academy` with unique index on `Slug`, `DefaultRetentionDays = 1825` (5 years), and map `GET /api/public/academies/{slug}/branding` in `AcademyEndpoints.MapAcademyEndpoints(IEndpointRouteBuilder)`.

- [ ] **Step 5: Run test to verify it passes**

Run: `dotnet test backend/DojoMaster.sln --filter BrandingTests`
Expected: PASS (2 passed).

- [ ] **Step 6: Commit**

```bash
git add backend/
git commit -m "feat(api): scaffold .NET solution, PostgreSQL DbContext, and academy white-label branding"
```

---

### Task 2: Authentication (JWT + Refresh Token) & RBAC Multi-Tenant Guards (RF-01, RF-04)

**Files:**
- Create: `backend/src/DojoMaster.Api/Data/Entities/User.cs`
- Create: `backend/src/DojoMaster.Api/Features/Auth/JwtTokenService.cs`
- Create: `backend/src/DojoMaster.Api/Features/Auth/AuthEndpoints.cs`
- Modify: `backend/src/DojoMaster.Api/Data/AppDbContext.cs`
- Modify: `backend/src/DojoMaster.Api/Program.cs`
- Create: `backend/tests/DojoMaster.Tests/Auth/AuthAndRbacTests.cs`

**Interfaces:**
- Consumes: `Academy`, `AppDbContext`, `ITenantContext`
- Produces:
  - `User` entity (`Id`, `AcademyId`, `Email`, `Cpf`, `Rg`, `PhoneWhatsapp`, `AvatarUrl`, `PasswordHash`, `Role` enum: `Admin`, `Teacher`, `Member`)
  - `IJwtTokenService.IssueTokens(User user)` -> `AuthTokenResponse(string AccessToken, string RefreshToken, DateTime ExpiresAtUtc)`
  - `POST /api/auth/login` (accepts `academySlug`, `identifier` = email or CPF, `password`) -> `200 OK` (`AuthTokenResponse`) or `401` (`INVALID_CREDENTIALS`)
  - `POST /api/auth/refresh` -> `200 OK` (`AuthTokenResponse`)
  - `GET /api/auth/me` -> `200 OK` (`CurrentUserDto`)
  - Authorization policies: `"AdminOnly"`, `"TeacherOrAdmin"`, `"Authenticated"`

- [ ] **Step 1: Write failing tests for login (by email and CPF), token refresh, and AdminOnly RBAC guard**

In `backend/tests/DojoMaster.Tests/Auth/AuthAndRbacTests.cs`:
- `Login_WithEmailAndPassword_ReturnsJwtWithAcademyIdAndRoleClaims`
- `Login_WithCpfAndPassword_ReturnsJwt`
- `PutAcademyBranding_AsMember_Returns403Forbidden`
- `PutAcademyBranding_AsAdmin_UpdatesBrandingAndReturns200`

- [ ] **Step 2: Run tests to verify they fail**

Run: `dotnet test backend/DojoMaster.sln --filter AuthAndRbacTests`
Expected: FAIL.

- [ ] **Step 3: Implement `User`, `JwtTokenService` (BCrypt + HMAC-SHA256 JWT + DB-stored hashed refresh tokens), `TenantContext` claim hydration, and `AuthEndpoints`**

Enforce composite unique index `(AcademyId, Email)` on `User` and add `PUT /api/academies/me/branding` protected by `"AdminOnly"`.

- [ ] **Step 4: Run tests to verify they pass**

Run: `dotnet test backend/DojoMaster.sln --filter AuthAndRbacTests`
Expected: PASS (4 passed).

- [ ] **Step 5: Commit**

```bash
git add backend/
git commit -m "feat(auth): add JWT/refresh auth, RBAC policies, and tenant claim scoping"
```

---

### Task 3: Modalities, Teachers & Student-Teacher Assignments (RF-02, RF-03)

**Files:**
- Create: `backend/src/DojoMaster.Api/Data/Entities/Modality.cs`
- Create: `backend/src/DojoMaster.Api/Data/Entities/Teacher.cs`
- Create: `backend/src/DojoMaster.Api/Features/Teachers/TeacherEndpoints.cs`
- Modify: `backend/src/DojoMaster.Api/Data/AppDbContext.cs`
- Create: `backend/tests/DojoMaster.Tests/Teachers/TeacherAssignmentTests.cs`

**Interfaces:**
- Consumes: `Academy`, `User`, `ITenantContext`, `"AdminOnly"` policy
- Produces:
  - `Modality` entity (`Id`, `AcademyId`, `Name`, `IsActive`) — seeded with the 11 official modalities (`Jiu-Jitsu`, `Muay Thai`, `Capoeira`, `Kickboxing`, `Boxe`, `Crossfight`, `Judô`, `Karatê`, `Taekwondo`, `Funcional`, `Defesa Pessoal`)
  - `Teacher` entity (`Id`, `AcademyId`, `UserId`, `FullName`, `IsActive`, `Modalities`)
  - `POST /api/teachers`, `GET /api/teachers`, `PUT /api/teachers/{id}`, `GET /api/modalities`

- [ ] **Step 1: Write failing tests for teacher creation, modality seeding, and tenant isolation**

In `backend/tests/DojoMaster.Tests/Teachers/TeacherAssignmentTests.cs`:
- `CreateTeacher_AsAdmin_CreatesUserWithTeacherRoleAndLinksModalities`
- `GetTeachers_OnlyReturnsTeachersFromAuthenticatedAcademy`

- [ ] **Step 2: Run tests to verify they fail**

Run: `dotnet test backend/DojoMaster.sln --filter TeacherAssignmentTests`
Expected: FAIL.

- [ ] **Step 3: Implement `Modality`, `Teacher`, global `AcademyId` query filters, and `TeacherEndpoints`**

- [ ] **Step 4: Run tests to verify they pass**

Run: `dotnet test backend/DojoMaster.sln --filter TeacherAssignmentTests`
Expected: PASS.

- [ ] **Step 5: Commit**

```bash
git add backend/
git commit -m "feat(teachers): add modalities catalog and teacher management endpoints"
```

---

### Task 4: Student Registration, 1:N Family/Guardian Model, PAR-Q (Lei RJ 6765/2014), Public Enrollment & Generic Avatars (RF-05..RF-09, RF-27)

**Files:**
- Create: `backend/src/DojoMaster.Api/Common/Storage/IFileStorage.cs`
- Create: `backend/src/DojoMaster.Api/Common/Storage/LocalFileStorage.cs`
- Create: `backend/src/DojoMaster.Api/Data/Entities/Student.cs`
- Create: `backend/src/DojoMaster.Api/Data/Entities/ParqForm.cs`
- Create: `backend/src/DojoMaster.Api/Features/Students/AvatarResolver.cs`
- Create: `backend/src/DojoMaster.Api/Features/Students/EnrollmentService.cs`
- Create: `backend/src/DojoMaster.Api/Features/Students/PublicEnrollmentEndpoints.cs`
- Create: `backend/src/DojoMaster.Api/Features/Students/StudentEndpoints.cs`
- Modify: `backend/src/DojoMaster.Api/Data/AppDbContext.cs`
- Create: `backend/tests/DojoMaster.Tests/Students/EnrollmentAndFamilyTests.cs`

**Interfaces:**
- Consumes: `Academy`, `User`, `Modality`, `Teacher`, `IFileStorage`
- Produces:
  - `Student` entity (all SRS Section 7 fields, including `UserId?`, `GuardianUserId?`, `MedicalCertificateStatus`, `LegacyPaperSigned`, `WaiverAcceptedAt`, `WaiverIp`, `WaiverStudentSignatureUrl`, `WaiverGuardianSignatureUrl`)
  - `ParqForm` entity (`Q1HeartBp`..`Q8OtherReason`, `HasPositiveAnswer`, `Location`, `SignedAt`)
  - `AvatarResolver.Resolve(string? customAvatarUrl, Sex sex, DateOnly birthDate, DateOnly today, bool isAnonymized)` -> `string` (returns custom URL or deterministic generic asset key by `sex` + `Kids`/`Juvenil`/`Adulto`/`Master`)
  - `IEnrollmentService.EnrollAsync(Guid academyId, EnrollStudentRequest req, string? clientIp)` -> `EnrollmentResult`
  - `POST /api/public/academies/{slug}/enroll` (unauthenticated, creates student + PAR-Q + waiver + guardian link)
  - `POST /api/students` (Admin), `PUT /api/students/{id}/teachers` (Admin assigns teachers)

- [ ] **Step 1: Write failing tests covering enrollment, Review Focus #1, #2, #3, and generic avatars**

In `backend/tests/DojoMaster.Tests/Students/EnrollmentAndFamilyTests.cs`:
- `Enroll_MinorWithoutGuardian_Returns400_MinorGuardianRequired` *(Review Focus #1)*
- `Enroll_WithAnyParqYes_SetsMedicalCertificateStatusToPendingUpload` *(Review Focus #2)*
- `Enroll_WithAllParqNo_SetsMedicalCertificateStatusToNotRequired` *(Review Focus #2)*
- `Enroll_OneGuardianManagingTwoMinorSiblingsAndOwnAdultProfile_SucceedsWithoutUniqueCollisions` *(Review Focus #3)*
- `AvatarResolver_WithoutCustomPhoto_ReturnsExpectedCategoryBySexAndAge` (`M` 9yo -> `avatar-kids-m`, `F` 32yo -> `avatar-adult-f`, `M` 45yo -> `avatar-master-m`)
- `PublicEnroll_SavesSignatureToFileStorage_AndRecordsWaiverIpAndLgpdConsent`

- [ ] **Step 2: Run tests to verify they fail**

Run: `dotnet test backend/DojoMaster.sln --filter EnrollmentAndFamilyTests`
Expected: FAIL.

- [ ] **Step 3: Implement `IFileStorage`, `Student`, `ParqForm`, `AvatarResolver`, `EnrollmentService`, and endpoints**

Configure partial unique index on `STUDENTS (AcademyId, Cpf) WHERE Cpf IS NOT NULL` so anonymized records (`Cpf = NULL`) and minor siblings without individual emails never collide.

- [ ] **Step 4: Run tests to verify they pass**

Run: `dotnet test backend/DojoMaster.sln --filter EnrollmentAndFamilyTests`
Expected: PASS (6 passed).

- [ ] **Step 5: Commit**

```bash
git add backend/
git commit -m "feat(students): add full enrollment, 1:N guardian family model, PAR-Q rules, public signup, and generic avatars"
```

---

### Task 5: Comorbidities, Medical Certificate Review & Student/Teacher Views (RF-08, RF-11, RF-20, RF-21, RN-05)

**Files:**
- Create: `backend/src/DojoMaster.Api/Data/Entities/ComorbidityFlag.cs`
- Create: `backend/src/DojoMaster.Api/Features/Comorbidities/ComorbidityEndpoints.cs`
- Modify: `backend/src/DojoMaster.Api/Features/Students/StudentEndpoints.cs`
- Modify: `backend/src/DojoMaster.Api/Data/AppDbContext.cs`
- Create: `backend/tests/DojoMaster.Tests/Comorbidities/ComorbidityAndIsolationTests.cs`

**Interfaces:**
- Consumes: `Student`, `Teacher`, `IFileStorage`, `AvatarResolver`
- Produces:
  - `ComorbidityFlag` entity (`Id`, `StudentId`, `CreatedByUserId`, `Title`, `Description`, `Severity`: `Info`/`Attention`/`Critical`, `IsActive`, `CreatedAt`)
  - `POST /api/students/{id}/comorbidities`, `PUT /api/students/{id}/comorbidities/{flagId}`, `DELETE /api/students/{id}/comorbidities/{flagId}` (Admin or assigned Teacher)
  - `POST /api/students/{id}/medical-certificate` (upload -> sets `PendingReview`) & `PATCH /api/students/{id}/medical-certificate/review` (Admin sets `Approved`/`Rejected` + optional `ValidUntil`)
  - `GET /api/me/profiles` (Member/Guardian lists own profile + all dependent children with assigned teachers, resolved avatar, PAR-Q & certificate status)
  - `GET /api/teacher/students` (Teacher lists assigned students with filters: `hasComorbidity`, `medicalCertPending`, `status`)

- [ ] **Step 1: Write failing tests for comorbidity flags, medical certificate approval workflow, and Review Focus #4**

In `backend/tests/DojoMaster.Tests/Comorbidities/ComorbidityAndIsolationTests.cs`:
- `AddComorbidity_AsAssignedTeacher_CreatesHighlightedFlag`
- `GetStudentDetail_AsUnassignedTeacher_Returns403Forbidden` *(Review Focus #4)*
- `GetStudentDetail_AcrossTenants_Returns404NotFound` *(Review Focus #4)*
- `MedicalCertificateUpload_TransitionsToPendingReview_ThenAdminApproves`
- `GetMyProfiles_AsGuardianWhoAlsoTrains_ReturnsSelfAndAllDependentsWithAssignedTeachers`

- [ ] **Step 2: Run tests to verify they fail**

Run: `dotnet test backend/DojoMaster.sln --filter ComorbidityAndIsolationTests`
Expected: FAIL.

- [ ] **Step 3: Implement `ComorbidityFlag`, `ComorbidityEndpoints`, medical certificate endpoints, and Teacher/Member query endpoints**

- [ ] **Step 4: Run tests to verify they pass**

Run: `dotnet test backend/DojoMaster.sln --filter ComorbidityAndIsolationTests`
Expected: PASS (5 passed).

- [ ] **Step 5: Commit**

```bash
git add backend/
git commit -m "feat(health): add comorbidity flags, medical certificate review workflow, and teacher/member views"
```

---

### Task 6: Official 4-Page Enrollment PDF Generator with Tenant Branding (RF-10, RF-26)

**Files:**
- Create: `backend/src/DojoMaster.Api/Features/Pdf/IEnrollmentPdfGenerator.cs`
- Create: `backend/src/DojoMaster.Api/Features/Pdf/OfficialEnrollmentPdfDocument.cs`
- Create: `backend/src/DojoMaster.Api/Features/Pdf/PdfEndpoints.cs`
- Modify: `backend/src/DojoMaster.Api/DojoMaster.Api.csproj` (add `QuestPDF`)
- Create: `backend/tests/DojoMaster.Tests/Pdf/EnrollmentPdfTests.cs`

**Interfaces:**
- Consumes: `Academy`, `Student`, `ParqForm`, `IFileStorage`
- Produces:
  - `IEnrollmentPdfGenerator.Generate(EnrollmentPdfModel model)` -> `byte[]`
  - `GET /api/students/{id}/enrollment-pdf` (Admin, assigned Teacher, or owning Student/Guardian) -> `200 OK` (`application/pdf`)

- [ ] **Step 1: Write failing tests verifying 4-page PDF output, dynamic academy branding, minor declaration, and RBAC**

In `backend/tests/DojoMaster.Tests/Pdf/EnrollmentPdfTests.cs`:
- `GeneratePdf_ProducesValid4PagePdf_ContainingStudentNameModalitiesParqAndLei6765Text`
- `GetEnrollmentPdfEndpoint_AsStudentOwner_ReturnsApplicationPdf`
- `GetEnrollmentPdfEndpoint_AsOtherStudent_Returns403Forbidden`

- [ ] **Step 2: Run tests to verify they fail**

Run: `dotnet test backend/DojoMaster.sln --filter EnrollmentPdfTests`
Expected: FAIL.

- [ ] **Step 3: Implement `OfficialEnrollmentPdfDocument` with QuestPDF**

Layout matching `Ficha cadastro Michael Queixo BJJ.pdf` (SRS Section 10):
- Page 1: Academy header/logo/watermark/primary color, personal fields, 12-modality checkbox grid, plan/payment fields, conditional *Declaração para Menores de Idade* (with guardian RG/CPF), signature images, academy address footer.
- Pages 2–3: 8 PAR-Q questions with checked `SIM`/`NÃO` boxes, local, date, signatures.
- Page 4: Full verbatim text of *Lei Estadual RJ nº 6765 de 05 de maio de 2014* (Arts. 1º, 2º, parágrafo único, 3º), local, date, signatures.

- [ ] **Step 4: Run tests to verify they pass**

Run: `dotnet test backend/DojoMaster.sln --filter EnrollmentPdfTests`
Expected: PASS (3 passed).

- [ ] **Step 5: Commit**

```bash
git add backend/
git commit -m "feat(pdf): add QuestPDF 4-page official enrollment form generator with tenant branding"
```

---

### Task 7: LGPD Deletion/Anonymization, Data Export & Automatic Inactive Retention Worker (RF-23, RF-24, RF-25, RN-06)

**Files:**
- Create: `backend/src/DojoMaster.Api/Data/Entities/LgpdAuditLog.cs`
- Create: `backend/src/DojoMaster.Api/Features/Lgpd/LgpdService.cs`
- Create: `backend/src/DojoMaster.Api/Features/Lgpd/RetentionPurgeWorker.cs`
- Create: `backend/src/DojoMaster.Api/Features/Lgpd/LgpdEndpoints.cs`
- Modify: `backend/src/DojoMaster.Api/Data/AppDbContext.cs`
- Modify: `backend/src/DojoMaster.Api/Program.cs`
- Create: `backend/tests/DojoMaster.Tests/Lgpd/LgpdDeletionAndRetentionTests.cs`

**Interfaces:**
- Consumes: `Student`, `ParqForm`, `ComorbidityFlag`, `IFileStorage`
- Produces:
  - `LgpdAuditLog` entity (`Id`, `AcademyId`, `SubjectStudentId`, `Action`, `PerformedByRole`, `ExecutedAt`) — zero PII
  - `ILgpdService.AnonymizeStudentAsync(Guid academyId, Guid studentId, string performedByRole)` -> `Result`
  - `ILgpdService.RunRetentionPurgeAsync(DateTime utcNow)` -> `int` (count purged)
  - `POST /api/lgpd/students/{id}/delete` (Admin or owning Student/Guardian) -> `204 No Content` or `409 Conflict` (`ACTIVE_ENROLLMENT_DELETE_BLOCKED`)
  - `GET /api/lgpd/students/{id}/export` -> `200 OK` (JSON data export for titular)

- [ ] **Step 1: Write failing tests covering Review Focus #5, data export, and retention auto-purge**

In `backend/tests/DojoMaster.Tests/Lgpd/LgpdDeletionAndRetentionTests.cs`:
- `DeleteStudentData_WhenStatusIsActive_Returns409_ActiveEnrollmentDeleteBlocked` *(Review Focus #5)*
- `DeleteStudentData_WhenStatusIsInactive_PurgesStorageFilesDeletesHealthDataAnonymizesPiiAndWritesPiiFreeAuditLog` *(Review Focus #5)*
- `RunRetentionPurge_AutomaticallyAnonymizesInactiveStudentsPastDataRetentionUntil`
- `ExportStudentData_AsGuardian_ReturnsDependentJsonPayload`

- [ ] **Step 2: Run tests to verify they fail**

Run: `dotnet test backend/DojoMaster.sln --filter LgpdDeletionAndRetentionTests`
Expected: FAIL.

- [ ] **Step 3: Implement `LgpdAuditLog`, `LgpdService`, `RetentionPurgeWorker` (`BackgroundService` running daily), and `LgpdEndpoints`**

Ensure `AnonymizeStudentAsync` sets `Status = StudentStatus.Anonymized`, `FullName = "Titular Anonimizado"`, nulls `Cpf`/`Email`/`Phone`/`AddressJson`/`AvatarUrl`/`MedicalCertificateUrl`/signature URLs, deletes all files from `IFileStorage`, removes `ParqForms` and `ComorbidityFlags`, and writes `LgpdAuditLog`.

- [ ] **Step 4: Run full test suite**

Run: `dotnet test backend/DojoMaster.sln`
Expected: PASS (all tasks' tests green).

- [ ] **Step 5: Commit**

```bash
git add backend/
git commit -m "feat(lgpd): add titular deletion/anonymization, data export, and automated inactive retention purge worker"
```
