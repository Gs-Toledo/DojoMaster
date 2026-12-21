# Visão Geral da API — DojoMaster

A API REST do DojoMaster é construída em **ASP.NET Core (.NET 9)** com autenticação **JWT Bearer**, políticas de autorização por perfil (`AdminOnly`, `TeacherOrAdmin`, `Authenticated`) e respostas de erro padronizadas.

---

## Contrato de Erros (`ApiError`)

Todas as falhas de domínio e validação retornam um payload estruturado pronto para tradução no frontend (`i18n`):

```json
{
  "errorCode": "INVOICE_ALREADY_PAID",
  "message": "Esta fatura já foi liquidada."
}
```

Enums são serializados como strings via `JsonStringEnumConverter`.

---

## Endpoints por Domínio

### Público (`AllowAnonymous`)
| Método | Rota | Descrição |
|---|---|---|
| `GET` | `/api/public/academies` | Lista academias cadastradas (nome, slug, endereço, logo e cores) para o `Autocomplete` de login. |
| `GET` | `/api/public/academies/{slug}/branding` | Retorna identidade visual white-label da academia. |
| `GET` | `/api/public/academies/{slug}/modalities` | Lista modalidades ativas da academia para a ficha pública. |
| `POST` | `/api/public/academies/{slug}/enroll` | Submete matrícula pública (dados pessoais, responsável se menor, questionário de saúde e assinatura). |

### Autenticação & Perfil (`/api/auth`)
| Método | Rota | Política | Descrição |
|---|---|---|---|
| `POST` | `/api/auth/login` | `AllowAnonymous` | Login por e-mail ou CPF (com sanitização de entrada); retorna JWT + Refresh Token. |
| `POST` | `/api/auth/refresh` | `AllowAnonymous` | Rotação atômica de Refresh Token. |
| `GET` | `/api/auth/me` | `Authenticated` | Dados do usuário autenticado (`fullName`, `email`, `cpf`, `phoneWhatsapp`, `avatarUrl`, `role`) e tenant atual. |
| `PUT` | `/api/auth/me` | `Authenticated` | Atualiza dados pessoais (`fullName`, `phoneWhatsapp`, `avatarUrl`) e senha (validando senha atual). |

### Branding & Modalidades
| Método | Rota | Política | Descrição |
|---|---|---|---|
| `PUT` | `/api/academies/me/branding` | `AdminOnly` | Atualiza cores, nome, endereço e URLs visuais do tenant. |
| `GET` | `/api/modalities` | `Authenticated` | Lista modalidades da academia. |
| `POST` | `/api/modalities` | `AdminOnly` | Cadastra nova modalidade. |

### Alunos, Professores, Comorbidades & PDF
| Método | Rota | Política | Descrição |
|---|---|---|---|
| `POST` | `/api/students` | `AdminOnly` | Cadastro administrativo de aluno. |
| `GET` | `/api/students` | `AdminOnly` | Lista alunos com filtros. |
| `GET` | `/api/students/{id}` | `Authenticated` | Detalhes do aluno (validando ownership/role). |
| `PUT` | `/api/students/{id}/teachers` | `AdminOnly` | Vincula professores ao aluno. |
| `PATCH` | `/api/students/{id}/status` | `AdminOnly` | Altera status (`Active`, `Paused`, `Inactive`) e cancela faturas abertas quando aplicável. |
| `POST` | `/api/students/{id}/medical-certificate` | `Authenticated` | Envio de atestado médico. |
| `PATCH` | `/api/students/{id}/medical-certificate/review` | `AdminOnly` | Aprova ou rejeita atestado médico. |
| `GET` | `/api/students/{id}/enrollment-pdf` | `Authenticated` | Gera e baixa a ficha oficial de 4 páginas em PDF. |
| `GET` | `/api/me/profiles` | `Authenticated` | Retorna os perfis vinculados ao Aluno/Responsável (`1:N`). |
| `GET` | `/api/teacher/students` | `TeacherOrAdmin` | Lista alunos visíveis ao professor com status financeiro e comorbidades. |
| `POST` / `PUT` / `DELETE` | `/api/students/{studentId}/comorbidities[/{flagId}]` | `TeacherOrAdmin` | CRUD de alertas de comorbidade por aluno. |
| `POST` / `GET` / `PUT` | `/api/teachers[/{id}]` | `AdminOnly` / `Authenticated` | Gestão e listagem de professores. |

### Financeiro & WhatsApp
| Método | Rota | Política | Descrição |
|---|---|---|---|
| `POST` / `GET` / `PUT` | `/api/plans[/{id}]` | `AdminOnly` | Gestão de planos financeiros. |
| `POST` / `GET` | `/api/subscriptions` | `AdminOnly` | Criação e listagem de assinaturas recorrentes. |
| `GET` | `/api/invoices` | `AdminOnly` | Listagem de cobranças/faturas. |
| `POST` | `/api/invoices/{id}/pay-manual` | `AdminOnly` | Baixa manual de fatura. |
| `POST` | `/api/invoices/{id}/waive` | `AdminOnly` | Isenção de fatura. |
| `GET` / `PUT` | `/api/billing/notification-rules` | `AdminOnly` | Consulta e configuração da régua WhatsApp (`D-3`, `D0`, `D+3`). |
| `GET` | `/api/billing/notifications` | `AdminOnly` | Histórico de disparos e status de entrega. |
| `POST` | `/api/invoices/{id}/resend-whatsapp` | `AdminOnly` | Reenvio manual de cobrança via WhatsApp. |

### Dashboards
| Método | Rota | Política | Descrição |
|---|---|---|---|
| `GET` | `/api/dashboard/financial` | `AdminOnly` | KPIs financeiros mensais, inadimplência e próximos vencimentos. |
| `GET` | `/api/dashboard/students` | `AdminOnly` | KPIs de alunos, distribuição por modalidade, atestados e comorbidades. |

### Webhooks (`AllowAnonymous` com validação de assinatura/token)
| Método | Rota | Descrição |
|---|---|---|
| `POST` | `/api/webhooks/asaas` | Reconciliação idempotente de eventos de pagamento do Asaas. |
| `GET` | `/api/webhooks/whatsapp` | Handshake de verificação da Meta WhatsApp Cloud API. |
| `POST` | `/api/webhooks/whatsapp` | Atualização de status de entrega validada via `X-Hub-Signature-256`. |
