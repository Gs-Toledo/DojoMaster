# Arquitetura — DojoMaster

Este documento descreve a arquitetura técnica da v1 do **DojoMaster**, projetada para operar inicialmente em uma academia multi-modalidade com isolamento lógico multi-tenant pronto para expansão SaaS.

---

## Visão Geral

```mermaid
flowchart LR
    Web["Web App (Next.js 15 + React 19 + MUI v7 + TanStack Query)"]
    Mobile["Mobile App (Roadmap — React Native)"]
    Api["DojoMaster.Api (.NET 9 Web API)"]
    Services["DojoMaster.Services (Casos de Uso & Contratos)"]
    Domain["DojoMaster.Domain (Entidades & Regras Puras)"]
    Infra["DojoMaster.Infrastructure (EF Core 9, Repositórios, Adapters, Workers)"]
    Db[("PostgreSQL 17")]
    Storage[("File Storage (Local / S3-R2)")]
    Asaas["Asaas API (Boleto/Bolix, Pix, Cartão)"]
    Meta["Meta WhatsApp Cloud API"]

    Web -->|REST + JWT| Api
    Mobile -.->|REST + JWT| Api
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

---

## Backend (`backend/`) — Clean Architecture (.NET 9)

O backend é organizado em 4 projetos com isolamento estrito de dependências, **repositórios explícitos + Unit of Work** e **Controllers clássicos (`[ApiController]`)**:

| Projeto | Responsabilidade | Dependências |
|---|---|---|
| `DojoMaster.Domain` | Entidades de domínio, enums, catálogo de modalidades (`ModalityCatalog`) e resolução de avatares (`AvatarResolver`). | Nenhuma (zero pacotes NuGet). |
| `DojoMaster.Services` | Casos de uso, DTOs, `ServiceResult<T>`, `ApiError(errorCode, message)`, `IUnitOfWork`, interfaces de repositório (`I*Repository`) e contratos externos (`IPaymentGateway`, `IWhatsAppClient`, `IFileStorage`, `IEnrollmentPdfGenerator`). | Apenas `DojoMaster.Domain`. |
| `DojoMaster.Infrastructure` | `AppDbContext` (EF Core 9 + `Npgsql` PostgreSQL 17), migrations, implementações de repositórios, `AsaasPaymentGateway`, `MetaWhatsAppClient`, `OfficialEnrollmentPdfDocument` (QuestPDF), `LocalFileStorage` e `BackgroundService` workers. | `Domain`, `Services`, EF Core, Npgsql, QuestPDF. |
| `DojoMaster.Api` | Controllers finos, autenticação JWT + Refresh Token, políticas RBAC (`AdminOnly`, `TeacherOrAdmin`, `Authenticated`), `HttpTenantContext`, CORS e endpoints de webhooks. | `Domain`, `Services`, `Infrastructure`. |
| `DojoMaster.Tests` | Suíte de testes automatizados com `xUnit` + `WebApplicationFactory` cobrindo regras de domínio, fluxos financeiros, webhooks e geração de PDF. | `Api` + `xUnit`. |

### Multi-Tenancy Lógico & White-Label
- Todas as entidades vinculadas à academia carregam `AcademyId` com **Global Query Filters** no `AppDbContext` resolvidos via `ITenantContext` (`HttpTenantContext` a partir das claims do JWT ou slug público).
- Cada academia possui branding próprio (`name`, `slug`, `addressDisplay`, `logoUrl`, `iconUrl`, `watermarkUrl`, `bannerUrl`, `primaryColor`, `secondaryColor`) aplicado dinamicamente no Web App e na geração do PDF oficial de 4 páginas.

### Workers em Background (`BackgroundService`)
- **`BillingNotificationWorker`:** Avalia periodicamente a régua de cobrança (`D-3`, `D0`, `D+3`), evita duplicidade por fatura/regra e dispara lembretes via `IWhatsAppClient` com isolamento de falhas por fatura.
- **`RetentionPurgeWorker`:** Executa rotinas periódicas de limpeza e retenção de registros expirados.

---

## Web App (`web/`)

- **Framework:** Next.js 15 (App Router) + React 19 + TypeScript.
- **UI & Tema Dinâmico:** Material UI v7 (`@mui/material`, `@mui/icons-material`, `@mui/material-nextjs`) com `TenantThemeProvider` reconstruindo o `createTheme` a partir do branding do tenant.
- **Estado de Servidor & Requisições:** **TanStack Query (`@tanstack/react-query`)** com `QueryProvider` global e `queryKeys` centralizados para cache, invalidação automática em mutações e estados de carregamento/erro.
- **Cliente HTTP & Autenticação:** `ApiClient` com renovação *single-flight* de JWT em respostas `401` (`AuthContext`).
- **i18n:** Dicionário centralizado (`src/lib/i18n/pt-BR.json`) preparado para expansão multi-idioma (`en-US.json`), consumindo códigos padronizados (`ApiError.errorCode`) da API.
- **Testes:** Vitest + React Testing Library + `jsdom`.

### Rotas Principais
- `/login` — Autenticação por e-mail ou CPF.
- `/matricula/[slug]` — Ficha pública de matrícula com stepper, bloco condicional para menores, questionário de saúde e assinatura digital.
- `/portal` — Portal do Aluno/Responsável (alternância entre dependentes 1:N, histórico financeiro, PDF oficial e acompanhamento de saúde/atestado).
- `/teacher` — Painel do Professor (listagem de alunos, filtros financeiros e destaque/gestão de comorbidades).
- `/admin` — Painel Administrativo (dashboards financeiro e de alunos, `/admin/students`, `/admin/teachers`, `/admin/modalities`, `/admin/billing`, `/admin/whatsapp`, `/admin/branding`).
