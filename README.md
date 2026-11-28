# DojoMaster

Plataforma de gestão para academias e centros de treinamento de artes marciais multi-modalidade, projetada com foco inicial em **automação financeira (Boleto/Bolix, Pix e Cartão Recorrente)**, **bot de cobrança no WhatsApp**, **digitalização da ficha de matrícula com PAR-Q (Lei RJ nº 6765/2014)**, **gestão familiar 1:N** e **conformidade LGPD**.

O sistema nasce pronto para operar em uma academia e estruturado em **multi-tenancy lógico (`academy_id`)** com **personalização visual (white-label)** por academia e suporte futuro a múltiplos idiomas (v1 em `pt-BR`, preparado para i18n em `en-US`).

---

## Principais Recursos (v1)

- **Multi-Tenant & White-Label:** Identidade visual dinâmica por academia (nome, slug, logo, ícone, marca d'água, banner e cores) aplicada no Web App e no PDF oficial.
- **Autenticação & RBAC:** JWT + Refresh Token com rotação atômica, login por e-mail ou CPF e perfis `Admin`, `Professor` e `Aluno/Responsável`.
- **Ficha de Matrícula Completa & Link Público (`/matricula/{slug}`):**
  - Cadastro de dados pessoais, modalidades, plano e forma de pagamento.
  - **Gestão Familiar 1:N:** Responsável legal pode gerenciar múltiplos dependentes menores de idade e também possuir seu próprio perfil de aluno.
  - **PAR-Q (8 perguntas) + Lei Estadual RJ nº 6765/2014:** Flag automática e fluxo de envio/aprovação de atestado médico quando houver qualquer resposta positiva.
  - **Termo de Responsabilidade Digital + PDF Oficial:** Assinatura digital em tela e geração sob demanda de PDF fiel ao modelo oficial de 4 páginas.
- **Acompanhamento de Saúde no Tatame:** Marcação e destaque visual de **comorbidades** por Professores e Admins com níveis de severidade (`Info`, `Attention`, `Critical`).
- **Motor Financeiro (Asaas):** Planos, assinaturas recorrentes (Boleto/Bolix com multa/juros, Pix e Cartão Recorrente), baixa manual/isenção, webhooks idempotentes com reconciliação e **cancelamento automático de cobranças abertas ao trancar/inativar matrícula**.
- **Bot de Cobrança (Meta WhatsApp Cloud API):** Régua configurável (`D-3`, `D0`, `D+3`), roteamento automático de menores para o WhatsApp do responsável, prevenção de duplicidade, reenvio manual e webhooks de status de entrega (`Sent`, `Delivered`, `Read`, `Failed`).
- **Dashboards Administrativos:** Visão financeira mensal (receita prevista vs. recebida, inadimplência, próximos vencimentos) e visão de alunos (status, modalidades, atestados pendentes, comorbidades).
- **Conformidade LGPD:** Consentimento versionado (Arts. 11 e 14), exportação de dados do titular (JSON), auto-exclusão/anonimização pós-cancelamento com purga física de arquivos e redação de telefone em logs, e worker de purga automática por prazo legal de retenção.

---

## Arquitetura & Stack

### Backend (`backend/`) — Clean Architecture (.NET 9)
Separado em 4 projetos com isolamento estrito de dependências, **repositórios explícitos + Unit of Work** e **Controllers clássicos**:
- **`DojoMaster.Domain`** — Entidades, enums e regras puras de domínio (zero dependências externas).
- **`DojoMaster.Services`** — Casos de uso, DTOs e contratos (`I*Repository`, `IUnitOfWork`, `IPaymentGateway`, `IWhatsAppClient`, `IFileStorage`, `IEnrollmentPdfGenerator`).
- **`DojoMaster.Infrastructure`** — Entity Framework Core 9 + **PostgreSQL 17** (`Npgsql`), migrations, repositórios, `AsaasPaymentGateway`, `MetaWhatsAppClient`, `QuestPDF`, storage de arquivos e `BackgroundService` workers.
- **`DojoMaster.Api`** — ASP.NET Core Web API (Controllers finos, JWT/RBAC, CORS, webhooks).
- **`DojoMaster.Tests`** — Suíte de testes automatizados com xUnit + `WebApplicationFactory`.

### Web App (`web/`)
- **Next.js 15** (App Router) + **React 19** + **TypeScript**
- **Material UI (MUI)** com `createTheme` dinâmico por tenant
- **i18n** baseado em dicionários (`pt-BR.json`, preparado para `en-US.json`)
- **Vitest** + **React Testing Library**

### Mobile App *(Roadmap v1/v2)*
- **React Native** consumindo a mesma API REST `.NET 9`.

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
└── web/
    └── src/
        ├── app/                 # Rotas Next.js (login, matricula/[slug], portal, teacher, admin)
        ├── components/          # Componentes MUI reutilizáveis
        └── lib/                 # API client, Auth, i18n, TenantThemeProvider
```
