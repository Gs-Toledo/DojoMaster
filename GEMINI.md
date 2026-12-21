# GEMINI.md — DojoMaster

Regras e contexto base do repositório **DojoMaster** (plataforma multi-tenant white-label para gestão de academias de artes marciais).

## 1. Estrutura do Monorepo

```text
dojo-master/
├── backend/            # .NET 9 + PostgreSQL 17 (Clean Architecture em 4 projetos + tests/)
│   ├── src/DojoMaster.Domain/
│   ├── src/DojoMaster.Services/
│   ├── src/DojoMaster.Infrastructure/
│   ├── src/DojoMaster.Api/
│   └── tests/DojoMaster.Tests/
├── packages/shared/    # @dojomaster/shared (DTOs, ApiClient, queryKeys, i18n, formatters, sanitizers)
├── web/                # Next.js 15 + React 19 + TypeScript + Material UI v7 + TanStack Query
├── mobile/             # React Native / Expo + Expo Router + React Native Paper MD3 + TanStack Query
└── docs/               # Documentação pública (architecture.md, requirements.md, api-overview.md, onboarding-and-password-flow.md)
```

## 2. Stack & Ferramentas Utilizadas (Atual)

- **Backend (`backend/`):** `.NET 9`, `ASP.NET Core Web API` (Controllers clássicos), `Entity Framework Core 9`, `Npgsql` (**PostgreSQL 17**), `BCrypt.Net`, `JWT Bearer` + Refresh Token, `QuestPDF` (ficha oficial 4 páginas), integrações **Asaas** (Boleto/Bolix, Pix, Cartão Recorrente) e **Meta WhatsApp Cloud API**, `BackgroundService` workers, testes com **xUnit** + `WebApplicationFactory` + SQLite in-memory.
- **Shared Core (`packages/shared/`):** `TypeScript` estrito, `ApiClient` (fetch + refresh _single-flight_), DTOs, `queryKeys`, `i18n/pt-BR.json`, formatadores BRL/data/hex e sanitizadores de entrada.
- **Web (`web/`):** `Next.js 15` (App Router), `React 19`, `TypeScript`, **Material UI v7** (`@mui/material`, `@mui/icons-material`, `@mui/material-nextjs`), **TanStack Query v5**, **Vitest** + React Testing Library, **ESLint** (flat config) + `eslint-plugin-sonarjs`.
- **Mobile (`mobile/`):** `Expo SDK 53`, `React Native`, `Expo Router`, `TypeScript`, **React Native Paper (MD3)**, **TanStack Query v5**, `expo-secure-store`, `expo-clipboard`, `expo-file-system`, `expo-sharing`, `expo-document-picker`, **Jest (`jest-expo`)** + React Native Testing Library, **ESLint** + `eslint-plugin-sonarjs`.

## 3. Padrões a Adotar

### Backend

- **Clean Architecture em 4 camadas + Repositórios explícitos + `IUnitOfWork`:** `Domain` com zero dependências externas; `Services` sem referências a EF Core, ASP.NET ou `HttpClient`; `Infrastructure` concentra EF Core, repositórios, adapters e workers; `Api` com `[ApiController]` finos.
- **Ports & Adapters para integrações:** toda dependência externa atrás de interface em `Services` (`IPaymentGateway`, `IWhatsAppClient`, `IFileStorage`, `IEnrollmentPdfGenerator`, `IEmailSender`), com adapters _fake_ para dev/testes e adapters reais para produção.
- **Contratos & Multi-tenancy:** `ServiceResult<T>` + `ApiError(errorCode, message)`, `JsonStringEnumConverter`, isolamento lógico por `AcademyId` (Global Query Filters), webhooks idempotentes com validação de assinatura/token e transições monotônicas.
- **Evolução Modular SaaS:** novos módulos vendáveis devem seguir isolamento por módulo + Feature Gating por tenant (`AcademyModules` + `[RequireModule]` + `<ModuleGate>`).

### Frontend (`packages/shared/`, `web/`, `mobile/`)

- **Shared Core + Adapter Pattern:** centralizar lógica agnóstica em `@dojomaster/shared` e isolar APIs nativas/browser em `adapters/` (`localStorage` vs `expo-secure-store`, download web vs `expo-sharing`).
- **Frontend em camadas:** `adapters/`, `components/ui/`, `providers/`, `features/<domínio>/{hooks,components,utils}/` e rotas finas em `app/`.
- **TanStack Query com higiene de cache:** `useQuery`/`useMutation` com `queryKeys` centralizados, `invalidateQueries` explícito em mutações e `queryClient.clear()` em `login`, `logout` e `onUnauthorized`.
- **UI white-label & UX resiliente:** tema dinâmico por academia + Modo Claro/Escuro, labels amigáveis em `pt-BR`, `Autocomplete` em seleções pesquisáveis, seletor visual de cores, sanitização de e-mail/senha, `ConfirmDialog` antes de mutações de estado e `Skeleton`/spinners em carregamentos.

## 4. Anti-Patterns a Evitar

- **Vazar infraestrutura no domínio/serviços:** nunca injetar `AppDbContext`, EF Core, `HttpContext` ou `HttpClient` em `DojoMaster.Domain` ou `DojoMaster.Services`, nem colocar regra de negócio em Controllers.
- **Acoplamento de plataforma no `@dojomaster/shared`:** nunca importar `window`, `document`, `localStorage`, DOM ou módulos React Native/Expo dentro de `packages/shared`.
- **Duplicação entre Web e Mobile:** não replicar DTOs, `ApiClient`, `queryKeys`, `pt-BR.json`, formatadores ou sanitizadores entre `web/` e `mobile/`.
- **Tailwind no Web:** nunca adicionar Tailwind CSS em `web/`; usar exclusivamente **Material UI v7** (`sx` / `createTheme`).
- **Server state manual em `useEffect`:** evitar `fetch`/`apiClient` solto em `useEffect` para dados de servidor (usar TanStack Query); nunca omitir `queryClient.clear()` em troca de sessão (evita vazamento cross-user/cross-tenant).
- **Segurança fraca:** não salvar tokens em `AsyncStorage` no Mobile (usar `expo-secure-store`), não confiar apenas em validação de frontend, não logar PII/segredos e não usar _fail-open_ em produção para chaves de pagamento/WhatsApp.
- **UX descuidada:** evitar jargões técnicos em labels (ex: "slug"), evitar inputs de texto puro para cores ou seleção de academia, e não disparar ações que alteram estado sem `ConfirmDialog` ou feedback visual (`Skeleton`/spinner).
- **Ignorar portões de qualidade:** não commitar com avisos/erros de compilação, erros de `ESLint`/`sonarjs` ou testes quebrados.

## 5. Portões de Qualidade, Git & Documentação

- **Portões obrigatórios antes de commit:**
  - Backend: `dotnet test backend/DojoMaster.sln` (`0 erros`, `0 avisos`).
  - Web & Shared: `npm run lint` (`ESLint` + `sonarjs`, `0 erros`), `npm run typecheck`, `npm test` (Vitest) e `npm run build`.
  - Mobile: `npm run lint` (`ESLint` + `sonarjs`, `0 erros`), `npm run typecheck` e `npm test` (Jest).
- **Idioma:** comunicação com o usuário e UI/documentação pública em **Português (`pt-BR`)**.
- **Git hygiene:** desenvolver em branches `feat/*` ou `fix/*`, manter `.agents/`, `.superpowers/` e `docs/superpowers/` no `.gitignore` (apenas locais), e **sempre confirmar antes de fazer merge na `main` ou `git push`**.
- **Documentação pública:** manter `README.md` e `docs/` objetivos (arquitetura, stack, rotas e escopo), sem tutoriais longos e sem seções de LGPD/PAR-Q na documentação pública do GitHub.
- **Testes:** garantir cobertura mínima de testes unitários e de integração, revisar resultados de `Vitest` e `Jest`, e não commitar código com testes quebrados.
- **Bugs:** sempre criar teste que reproduza o bug antes de implementar a correção, garantindo que o problema seja efetivamente resolvido e prevenindo regressões futuras.
