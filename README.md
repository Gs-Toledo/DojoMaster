# DojoMaster

Plataforma de gestão para academias e centros de treinamento de artes marciais multi-modalidade, projetada com foco inicial em **controle de alunos**, **automação financeira (Boleto/Bolix, Pix e Cartão Recorrente)**, **bot de cobrança no WhatsApp**, **ficha digital de matrícula** e **gestão familiar 1:N**.

O sistema nasce estruturado em **multi-tenancy lógico (`academy_id`)** com **personalização visual (white-label)** por academia, núcleo compartilhado entre Web e Mobile (`@dojomaster/shared`) e preparado para evoluir para **módulos vendáveis por academia** e suporte multi-idioma (`pt-BR` na v1, pronto para `en-US`).

---

## Principais Recursos (v1)

- **Multi-Tenant & White-Label:** Identidade visual dinâmica por academia (nome, logo, ícone, marca d'água, banner e cores com seletor visual e prévia ao vivo) aplicada no Web App, Mobile App e PDF oficial, além de suporte a **Modo Claro / Escuro** por usuário.
- **Autenticação, Perfil & RBAC:** JWT + Refresh Token com rotação atômica, seleção de academia com `Autocomplete`, sanitização de credenciais, página de perfil (`/perfil`) para edição de dados e troca de senha, e perfis `Admin`, `Professor` e `Aluno/Responsável`.
- **Ficha de Matrícula Completa & Link Público (`/matricula/{slug}`):**
  - Cadastro de dados pessoais, modalidades, plano e forma de pagamento.
  - **Gestão Familiar 1:N:** Responsável legal pode gerenciar múltiplos dependentes menores de idade e também possuir seu próprio perfil de aluno.
  - **Termo de Responsabilidade Digital + PDF Oficial:** Assinatura digital em tela e geração sob demanda de PDF fiel ao modelo oficial de 4 páginas.
- **Acompanhamento de Saúde no Tatame:** Marcação e destaque visual de **comorbidades** por Professores e Admins com níveis de severidade (`Info`, `Attention`, `Critical`) e controle de atestado médico.
- **Motor Financeiro (Asaas):** Planos, assinaturas recorrentes (Boleto/Bolix com multa/juros, Pix e Cartão Recorrente), baixa manual/isenção, webhooks idempotentes com reconciliação e **cancelamento automático de cobranças abertas ao trancar/inativar matrícula**.
- **Bot de Cobrança (Meta WhatsApp Cloud API):** Régua configurável (`D-3`, `D0`, `D+3`), roteamento automático de menores para o WhatsApp do responsável, prevenção de duplicidade, reenvio manual e webhooks de status de entrega (`Sent`, `Delivered`, `Read`, `Failed`).
- **Dashboards Administrativos:** Visão financeira mensal (receita prevista vs. recebida, inadimplência, próximos vencimentos) e visão de alunos (status, modalidades, atestados pendentes, comorbidades).

---

## Arquitetura & Stack

### Backend (`backend/`) — Clean Architecture (.NET 9)
Separado em 4 projetos com isolamento estrito de dependências, **repositórios explícitos + Unit of Work** e **Controllers clássicos**:
- **`DojoMaster.Domain`** — Entidades, enums e regras puras de domínio (zero dependências externas).
- **`DojoMaster.Services`** — Casos de uso, DTOs e contratos (`I*Repository`, `IUnitOfWork`, `IPaymentGateway`, `IWhatsAppClient`, `IFileStorage`, `IEnrollmentPdfGenerator`).
- **`DojoMaster.Infrastructure`** — Entity Framework Core 9 + **PostgreSQL 17** (`Npgsql`), migrations, repositórios, `AsaasPaymentGateway`, `MetaWhatsAppClient`, `QuestPDF`, storage de arquivos e `BackgroundService` workers.
- **`DojoMaster.Api`** — ASP.NET Core Web API (Controllers finos, JWT/RBAC, CORS, webhooks).
- **`DojoMaster.Tests`** — Suíte de testes automatizados com xUnit + `WebApplicationFactory`.

### Núcleo Compartilhado (`packages/shared` — `@dojomaster/shared`)
- **Shared Core + Adapter Pattern** 100% agnóstico de DOM e React Native: DTOs da API, `ApiClient` com porta `TokenStorage` síncrona/assíncrona e refresh *single-flight*, `queryKeys` do TanStack Query, dicionário `i18n` (`pt-BR.json`), formatadores e sanitizadores.

### Web App (`web/`)
- **Next.js 15** (App Router) + **React 19** + **TypeScript**
- **Material UI (MUI v7)** com `createTheme` dinâmico por tenant e suporte a tema Claro/Escuro
- **TanStack Query (`@tanstack/react-query`)** para cache, sincronização e mutações com a API
- **ESLint + `eslint-plugin-sonarjs`** (regras SonarQube) + **Vitest** + **React Testing Library**

### Mobile App (`mobile/`)
- **React Native / Expo (SDK 53)** + **Expo Router** + **TypeScript**
- **React Native Paper (MD3)** com tema dinâmico white-label por tenant
- **TanStack Query** + `expo-secure-store`, `expo-clipboard`, `expo-file-system`, `expo-sharing`, `expo-document-picker`
- Arquitetura em camadas (`adapters/`, `components/ui/`, `providers/`, `features/`, rotas finas em `app/`)
- **ESLint + `eslint-plugin-sonarjs`** + **Jest (`jest-expo`)** + **React Native Testing Library**

---

## Documentação

- [Arquitetura Atual, Alvo v1.0 & Evolução Modular](docs/architecture.md)
- [Requisitos, Regras de Negócio & Roadmap](docs/requirements.md)
- [Visão Geral da API REST](docs/api-overview.md)
- [Fluxo de Importação Excel & Primeiro Acesso (Senha Temporária)](docs/onboarding-and-password-flow.md)
- [Roadmap & Próximas Features (GitHub Issues)](https://github.com/Gs-Toledo/DojoMaster/issues)

---

## Estrutura do Repositório

```text
dojo-master/
├── backend/
│   ├── DojoMaster.sln
│   ├── docker-compose.yml       # PostgreSQL 17 + MinIO (S3 local)
│   ├── src/
│   │   ├── DojoMaster.Domain/
│   │   ├── DojoMaster.Services/
│   │   ├── DojoMaster.Infrastructure/
│   │   └── DojoMaster.Api/
│   └── tests/
│       └── DojoMaster.Tests/
├── packages/
│   └── shared/                  # @dojomaster/shared (DTOs, ApiClient, queryKeys, i18n, sanitizers, formatters)
├── web/
│   └── src/
│       ├── app/                 # Rotas Next.js (login, matricula/[slug], portal, teacher, admin, perfil)
│       ├── components/          # Componentes MUI reutilizáveis e módulos de interface
│       └── lib/                 # Adapters, Auth, TanStack Query, i18n, TenantThemeProvider
├── mobile/
│   └── src/
│       ├── adapters/            # SecureStore, ApiClient, Clipboard, PDF share, Document Picker
│       ├── components/ui/       # Primitivos reutilizáveis (StatusChip, SeverityBadge, StateViews)
│       ├── providers/           # QueryProvider, AuthContext, TenantThemeProvider
│       ├── features/            # Módulos por domínio (auth, portal, teacher -> hooks/components/utils)
│       └── app/                 # Rotas finas Expo Router
└── docs/
    ├── architecture.md
    ├── requirements.md
    └── api-overview.md
```
