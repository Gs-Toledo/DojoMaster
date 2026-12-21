# Arquitetura — DojoMaster (Atual, Alvo v1.0 & Evolução Modular)

Este documento descreve a **arquitetura atual implementada**, a **arquitetura pretendida para o Go-Live da v1.0 em produção** (foco em controle de alunos e gestão financeira) e a **evolução planejada para SaaS Modular por Tenant**.

---

## 1. Arquitetura Atual (Implementada)

```mermaid
flowchart LR
    Web["Web App (Next.js 15 + React 19 + MUI v7 + TanStack Query)"]
    Mobile["Mobile App (React Native / Expo + Paper MD3 + TanStack Query)"]
    Shared["@dojomaster/shared (DTOs, ApiClient, queryKeys, i18n, formatters, sanitizers)"]
    Api["DojoMaster.Api (.NET 9 Web API)"]
    Services["DojoMaster.Services (Casos de Uso & Contratos)"]
    Domain["DojoMaster.Domain (Entidades & Regras Puras)"]
    Infra["DojoMaster.Infrastructure (EF Core 9, Repositórios, Adapters, Workers)"]
    Db[("PostgreSQL 17")]
    Storage[("File Storage (Local Dev)")]
    Asaas["Asaas API (Boleto/Bolix, Pix, Cartão)"]
    Meta["Meta WhatsApp Cloud API"]

    Web --> Shared
    Mobile --> Shared
    Web -->|REST + JWT| Api
    Mobile -->|REST + JWT| Api
    Api --> Services
    Services --> Domain
    Infra --> Services
    Infra --> Domain
    Api -. DI .-> Infra
    Infra --> Db
    Infra --> Storage
    Infra --> Asaas
    Infra --> Meta
    Asaas -->|Webhook| Api
    Meta -->|Webhook HMAC-SHA256| Api
```

### 1.1 Backend (`backend/`) — Clean Architecture (.NET 9)

Organizado em 4 projetos com isolamento estrito de dependências, **repositórios explícitos + Unit of Work** e **Controllers clássicos (`[ApiController]`)**:

| Projeto | Responsabilidade | Dependências |
|---|---|---|
| `DojoMaster.Domain` | Entidades de domínio, enums, catálogo de modalidades (`ModalityCatalog`) e resolução de avatares (`AvatarResolver`). | Nenhuma (zero pacotes NuGet). |
| `DojoMaster.Services` | Casos de uso, DTOs, `ServiceResult<T>`, `ApiError(errorCode, message)`, `IUnitOfWork`, interfaces de repositório (`I*Repository`) e portas externas (`IPaymentGateway`, `IWhatsAppClient`, `IFileStorage`, `IEnrollmentPdfGenerator`). | Apenas `DojoMaster.Domain`. |
| `DojoMaster.Infrastructure` | `AppDbContext` (EF Core 9 + `Npgsql` PostgreSQL 17), migrations, repositórios, `AsaasPaymentGateway`, `MetaWhatsAppClient`, `OfficialEnrollmentPdfDocument` (QuestPDF), `LocalFileStorage`, `DevelopmentDataSeeder` e `BackgroundService` workers. | `Domain`, `Services`, EF Core, Npgsql, QuestPDF. |
| `DojoMaster.Api` | Controllers finos, autenticação JWT + Refresh Token, políticas RBAC (`AdminOnly`, `TeacherOrAdmin`, `Authenticated`), `HttpTenantContext`, CORS e webhooks. | `Domain`, `Services`, `Infrastructure`. |
| `DojoMaster.Tests` | Suíte de testes automatizados com `xUnit` + `WebApplicationFactory` (70 testes). | `Api` + `xUnit`. |

### 1.2 Multi-Tenancy Lógico & White-Label
- Todas as entidades da academia carregam `AcademyId` com **Global Query Filters** no `AppDbContext`, resolvidos via `ITenantContext` (`HttpTenantContext` a partir das claims do JWT ou slug público).
- Cada academia possui branding dinâmico (`name`, `slug`, `addressDisplay`, `logoUrl`, `iconUrl`, `watermarkUrl`, `bannerUrl`, `primaryColor`, `secondaryColor`) aplicado em tempo real no Web App, Mobile App e no PDF oficial de 4 páginas.

### 1.3 Frontend — Shared Core + Adapter Pattern (`packages/shared`, `web/`, `mobile/`)

Para eliminar replicação de código entre Web e Mobile, o frontend adota **Shared Core + Adapter Pattern**:

- **`packages/shared` (`@dojomaster/shared`):** 100% agnóstico de DOM e React Native. Centraliza `types.ts`, `ApiClient` (com porta `TokenStorage` síncrona/assíncrona e refresh *single-flight* em `401`), `queryKeys.ts`, `i18n/pt-BR.json`, `formatters.ts` e `sanitizers.ts`.
- **`mobile/src/` (arquitetura em camadas de referência):**
  - `adapters/` — integrações nativas (`expo-secure-store`, `expo-clipboard`, `expo-file-system`, `expo-sharing`, `expo-document-picker`).
  - `components/ui/` — primitivos visuais reutilizáveis (`StatusChip`, `SeverityBadge`, `StateViews`).
  - `providers/` — `QueryProvider`, `AuthContext` (com `queryClient.clear()` em troca de sessão), `TenantThemeProvider` (`MD3LightTheme` dinâmico).
  - `features/<domínio>/` — `auth/`, `portal/`, `teacher/` divididos em `hooks/`, `components/` e `utils/`.
  - `app/` — rotas finas do Expo Router.
- **`web/src/` (Next.js 15 + React 19 + MUI v7 + TanStack Query):**
  - Rotas: `/login` (com `Autocomplete` de academias), `/matricula/[slug]`, `/portal`, `/teacher`, `/admin/*` (dashboards, alunos, professores, modalidades, financeiro, WhatsApp, branding com color picker) e `/perfil` (edição de dados, senha e alternância de tema Claro/Escuro).
  - Primitivos de UX: `ConfirmDialog`, `PageSkeleton` (`loading.tsx`), barra de progresso global no `AppShell` (`useIsFetching` / `useIsMutating`).
- **Qualidade contínua:** `ESLint + eslint-plugin-sonarjs` (0 erros), `tsc --noEmit`, Vitest (`web/`) e Jest (`mobile/`).

---

## 2. Arquitetura Alvo — v1.0 (Produção Financeira & Alunos)

Evoluções arquiteturais planejadas para o **Go-Live da v1.0** (rastreadas na [Issue #16](https://github.com/Gs-Toledo/DojoMaster/issues/16)):

```mermaid
flowchart LR
    Client["Web App (HTTPS)"] --> Edge["Rate Limiter (.NET 9) + CORS Prod"]
    Edge --> Api["DojoMaster.Api (.NET 9 — Fail-Closed)"]
    Api --> Pg[("PostgreSQL Gerenciado + Backup Diário")]
    Api --> R2[("S3FileStorage (Cloudflare R2 / AWS S3 + URLs Pré-assinadas)")]
    Api --> Email["IEmailSender (Resend / SMTP — Reset de Senha & Verificação)"]
    Api --> Asaas["Asaas Produção (Pix, Bolix, Cartão Recorrente + Webhooks)"]
    Api --> Meta["Meta WhatsApp Cloud API (Templates Aprovados + HMAC)"]
    Api --> Obs["Observabilidade (/health, Serilog Estruturado, Sentry)"]
```

Principais evoluções de infraestrutura e código para a v1.0:
1. **Storage Persistente (`S3FileStorage`):** substituir `LocalFileStorage` atrás de `IFileStorage` para Cloudflare R2 / AWS S3 com URLs pré-assinadas temporárias ([Issue #6](https://github.com/Gs-Toledo/DojoMaster/issues/6)).
2. **E-mail Transacional (`IEmailSender`):** porta desacoplada para recuperação de senha (*"Esqueci minha senha"*) e confirmação de e-mail ([Issue #9](https://github.com/Gs-Toledo/DojoMaster/issues/9), [#16](https://github.com/Gs-Toledo/DojoMaster/issues/16)).
3. **Hardening de Produção:** política *fail-closed* no startup quando chaves críticas (`Jwt:Key`, `Asaas`, `WhatsApp:AppSecret`) estiverem ausentes, Rate Limiting nativo em `/api/auth/login` e `/api/public/*`, paginação (`PagedResult<T>`) e bootstrap seguro do primeiro Admin.
4. **Observabilidade:** `/health`, logs estruturados (`Serilog` com `AcademyId` e `CorrelationId`) e monitoramento de falhas de webhooks/workers.
5. **Alinhamento de camadas do `web/`:** migrar `web/src/components/{admin,portal,teacher,enrollment}/` para o mesmo padrão `features/<módulo>/{hooks,components,utils}/` do `mobile/`, centralizando schemas `zod` e funções de API no `@dojomaster/shared` ([Issue #13](https://github.com/Gs-Toledo/DojoMaster/issues/13)).

---

## 3. Evolução Futura — Monólito Modular & Módulos Vendáveis (SaaS)

Para comercializar funcionalidades de forma modular por academia ([Issue #7](https://github.com/Gs-Toledo/DojoMaster/issues/7)), o sistema evoluirá sobre a base atual sem reescrita:

- **Feature Gating por Tenant (`AcademyModules`):** tabela por academia (`AcademyId`, `ModuleKey`, `IsEnabled`, `ExpiresAtUtc`) com cache `IMemoryCache`.
- **Proteção no Backend:** filtro `[RequireModule("Attendance")]` nos Controllers/Actions retornando `403` (`ApiError("MODULE_NOT_ENABLED", ...)`).
- **Proteção no Frontend:** `enabledModules` retornado em `/api/auth/me` + hook `useModuleEnabled` e componente `<ModuleGate>` ocultando menus e rotas de módulos não contratados.
- **Módulos planejados:** `Core`, `Billing`, `WhatsAppBot`, `Attendance`, `Curriculum`, `SocialProjects`, `Graduations`, `ProShop`.
- **Governança:** testes de arquitetura com `NetArchTest.Rules` validando fronteiras entre camadas e módulos.
