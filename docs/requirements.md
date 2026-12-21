# Requisitos, Regras de Negócio & Roadmap — DojoMaster

Resumo executivo do escopo implementado na **v1**, dos critérios de lançamento da **v1.0 em produção** e do **roadmap modular** do DojoMaster.

---

## 1. Perfis de Acesso (RBAC)

| Perfil | Escopo Atual (v1) |
|---|---|
| **`Admin`** | Gestão completa da academia: dashboards, alunos, professores, modalidades, planos, assinaturas, cobranças, régua WhatsApp, revisão de atestados médicos e branding white-label. |
| **`Teacher`** | Visualização dos alunos vinculados às suas turmas/modalidades, status financeiro para controle de acesso ao tatame e gestão de marcações de comorbidades. |
| **`Member`** | Acesso ao portal do Aluno/Responsável (Web e Mobile): alternância entre seu próprio perfil e dependentes menores (`1:N`), acompanhamento financeiro (cópia rápida de Pix/Boleto), envio de atestado médico e download/compartilhamento da ficha em PDF. |

*Evolução planejada ([Issue #8](https://github.com/Gs-Toledo/DojoMaster/issues/8)): suporte a **multi-perfil simultâneo** por usuário (ex: Professor que também treina como Aluno, com seletor de visão no menu).*

---

## 2. Gestão Familiar 1:N & Ficha Oficial

- **Menores de 18 anos:** Exigem preenchimento dos dados do responsável legal (nome, CPF, telefone/WhatsApp, e-mail).
- **Relação 1:N:** Um único usuário responsável pode gerenciar múltiplos dependentes menores sob a mesma conta e, opcionalmente, também possuir seu próprio perfil de aluno adulto.
- **Link Público de Matrícula (`/matricula/{slug}`):** Permite auto-cadastro completo do aluno/responsável com branding da academia, assinatura digital em tela e aceite versionado do termo de responsabilidade.
- **PDF Oficial de 4 Páginas:** Gerado sob demanda via QuestPDF contendo dados cadastrais, modalidades, declaração de menor (quando aplicável), informações de saúde, termo de responsabilidade e assinatura digital.
- **Avatares Genéricos:** Quando não há foto cadastrada, o sistema resolve automaticamente um avatar baseado em sexo e categoria etária (`Kids`, `Juvenil`, `Adult`, `Master`).

---

## 3. Acompanhamento de Saúde & Comorbidades

- Fluxo de envio e revisão administrativa de atestado médico quando requerido no cadastro (`MedicalCertificateStatus`: `NotRequired`, `PendingUpload`, `PendingReview`, `Approved`, `Rejected`).
- **Comorbidades:** Professores e Admins podem registrar alertas de saúde por aluno com níveis de severidade (`Info`, `Attention`, `Critical`) para destaque visual no tatame (Web e Mobile).

---

## 4. Motor Financeiro (Asaas)

- Planos mensais/recorrentes e formas de pagamento **Boleto/Bolix** (com multa e juros configuráveis), **Pix** e **Cartão Recorrente**.
- Baixa manual (`pay-manual`) e isenção (`waive`) pelo Admin, cancelando cobranças pendentes no gateway quando aplicável.
- **Webhooks idempotentes:** Processamento seguro de eventos do Asaas sem duplicar transições ou sobrescrever estados finais.
- **Trancamento / Inativação:** Ao alterar o status do aluno para `Paused` ou `Inactive`, todas as cobranças em aberto vinculadas são canceladas automaticamente para evitar cobranças indevidas.

---

## 5. Bot de Cobrança (Meta WhatsApp Cloud API)

- Régua configurável por academia (`D-3`, `D0`, `D+3`).
- **Roteamento de menores:** Notificações financeiras de alunos menores de idade são roteadas automaticamente para o WhatsApp do responsável legal.
- **Prevenção de duplicidade:** Controle por fatura + regra + data para evitar disparos repetidos, mantendo opção de reenvio manual pelo Admin (com confirmação explícita).
- **Webhooks de entrega:** Validação de assinatura HMAC-SHA256 (`X-Hub-Signature-256`) e atualização monotônica de status (`Sent` → `Delivered` → `Read` / `Failed`).

---

## 6. Experiência do Usuário & Personalização

- **Login simplificado:** Seleção de academia via `Autocomplete` com sanitização automática de espaços e caracteres invisíveis em e-mail/CPF e senha.
- **Perfil do Usuário (`/perfil`):** Edição de nome completo, WhatsApp, foto de avatar, troca de senha validada e alternância de **Modo Claro / Escuro** preservando as cores white-label da academia.
- **Segurança operacional na UI:** Diálogos de confirmação (`ConfirmDialog`) antes de ações que alteram estado, prévia em tempo real de identidade visual com seletor de cores, e `Skeleton`/spinners em carregamentos.

---

## 7. Escopo de Produção v1.0 & Roadmap Modular

Todos os itens planejados estão rastreados nas [Issues do repositório](https://github.com/Gs-Toledo/DojoMaster/issues):

### Go-Live v1.0 — Controle de Alunos & Financeiro ([Issue #16](https://github.com/Gs-Toledo/DojoMaster/issues/16))
- Recuperação de senha por e-mail (`IEmailSender`), validação E2E do ciclo mensal no Asaas, Storage S3/R2 ([#6](https://github.com/Gs-Toledo/DojoMaster/issues/6)), política fail-closed + Rate Limiting, backup/observabilidade, editor guiado de templates do Bot WhatsApp com prévia em tempo real, edição completa de aluno/assinatura, cobrança avulsa, flag enxuta de bolsista/isento, paginação, **importação de alunos via Excel com template** ([#17](https://github.com/Gs-Toledo/DojoMaster/issues/17)) e **senha padrão/temporária com troca obrigatória no primeiro login** ([#18](https://github.com/Gs-Toledo/DojoMaster/issues/18), detalhado em [docs/onboarding-and-password-flow.md](onboarding-and-password-flow.md)).

### Evolução Modular SaaS (v2+)
- **Arquitetura de Módulos Vendáveis por Tenant** ([#7](https://github.com/Gs-Toledo/DojoMaster/issues/7)) & **Multi-Academia SaaS** ([#5](https://github.com/Gs-Toledo/DojoMaster/issues/5))
- **Multi-Perfil de Usuário** ([#8](https://github.com/Gs-Toledo/DojoMaster/issues/8)) & **Sessão de Cadastro + Confirmação por E-mail** ([#9](https://github.com/Gs-Toledo/DojoMaster/issues/9))
- **Bolsistas & Turmas de Projeto Social** ([#10](https://github.com/Gs-Toledo/DojoMaster/issues/10))
- **Solicitação de Trancamento com Notificação e Consulta pelo Professor** ([#11](https://github.com/Gs-Toledo/DojoMaster/issues/11))
- **Controle de Frequência e Check-in nas Aulas** ([#4](https://github.com/Gs-Toledo/DojoMaster/issues/4))
- **Arquivo de Conteúdo de Aulas & Posições da Semana** ([#14](https://github.com/Gs-Toledo/DojoMaster/issues/14))
- **Controle de Graduações (Faixas, Graus e Exames)** ([#1](https://github.com/Gs-Toledo/DojoMaster/issues/1))
- **Documentos e Certificados de Professores com Validade e Alertas** ([#15](https://github.com/Gs-Toledo/DojoMaster/issues/15))
- **CRM de Aula Experimental & Alertas de Retenção/Aniversariantes** ([#12](https://github.com/Gs-Toledo/DojoMaster/issues/12))
- **Alinhamento em Camadas do Web, Paginação & Schemas Zod** ([#13](https://github.com/Gs-Toledo/DojoMaster/issues/13)) & **Switch de Idioma `PT-BR` ↔ `EN-US`** ([#3](https://github.com/Gs-Toledo/DojoMaster/issues/3))
