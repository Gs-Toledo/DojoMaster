# Documento de Requisitos de Software (SRS) & Design Arquitetural — DojoMaster (v1)

## 1. Visão Geral e Propósito

### Intenção
Construir uma plataforma própria para gestão da academia (inicialmente voltada para o Centro de Treinamento do autor, mas estruturada desde o dia 1 para suportar outras equipes/academias no futuro), priorizando na **v1** a resolução da maior dor operacional: **gestão financeira de mensalidades com envio automatizado de boleto/Bolix via bot próximo ao vencimento**, acompanhada da digitalização completa da ficha de cadastro, PAR-Q, termo de responsabilidade (com geração de PDF no modelo oficial), gestão de perfis (Admin, Professor, Aluno) e dashboards gerenciais leves.

### Objetivos (v1)
- Eliminar controle manual de mensalidades e cobrança de boletos via integração com gateway brasileiro (emissão + baixa automática via webhook + disparo automático no WhatsApp).
- Digitalizar 100% a ficha de matrícula (baseada na *Ficha de Cadastro — CT Michael Queixo JJ*), incluindo PAR-Q, declaração de menor e termo de responsabilidade, mantendo a opção de gerar/imprimir o **PDF fiel ao modelo oficial**.
- Dar visibilidade clara ao **Aluno** (perfil, ficha, professor vinculado, histórico financeiro e boletos em aberto) e ao **Professor** (seus alunos, status financeiro/boletos em aberto, ficha completa e marcação destacada de comorbidades).
- Entregar clientes **Web** (React/Next.js) e **Mobile** (React Native) consumindo uma API centralizada em **.NET** com **PostgreSQL**.

### Não-Objetivos (Fora da v1 — Roadmap v2+)
- Controle de graduações (faixas, graus, exames de faixa).
- Controle de frequência / check-in por catraca ou QR Code.
- Interface traduzida para inglês (a v1 será apenas **PT-BR**, mas estruturada para i18n).
- Onboarding self-service / cobrança SaaS para outras academias (o banco já nasce multi-tenant lógico com `academy_id`, mas o fluxo de venda/assinatura SaaS fica para depois).

### Anti-Objetivos (O que tornaria a v1 um fracasso)
- Exigir conferência manual de extrato bancário para dar baixa em boletos pagos.
- Usar solução de WhatsApp instável que gere bloqueio do número da academia.
- Deixar dados médicos (PAR-Q e comorbidades) expostos sem controle de permissão adequado à LGPD.

---

## 2. Abordagens Avaliadas & Decisão Arquitetural

| Abordagem | Descrição | Trade-offs | Decisão |
| :--- | :--- | :--- | :--- |
| **A. Gateway Brasileiro (Asaas/Efí) + WhatsApp Oficial (Meta Cloud API)** | Emissão recorrente de Boleto/Bolix via API, baixa automática por webhook e disparo via WhatsApp Cloud API (ou régua nativa do gateway). | Exige conta PJ no gateway e aprovação simples de template na Meta; custo por boleto/Pix efetivamente pago e risco zero de banimento. | **Escolhida** |
| **B. Gateway Brasileiro + Bot WhatsApp Não-Oficial (Evolution API/Baileys)** | Mesma camada financeira, mas disparo via sessão QR Code não-oficial. | Sem taxa por conversa da Meta, porém alto risco de banimento/queda de sessão e custo de manter serviço de sessão ativo. | Descartada |
| **C. Controle Manual de Boletos + Bot de Lembrete** | Upload manual de boletos do banco tradicional e disparo de lembrete. | Zero integração bancária, mas mantém trabalho manual mensal de emissão e baixa. | Descartada |

### Stack Definida
- **Web Client:** React / Next.js (TypeScript) — ideal para painel Admin, operação do Professor e acesso Web do Aluno.
- **Mobile Client:** React Native (TypeScript, ex: Expo) — focado no dia a dia de Alunos (boletos/Pix, ficha) e Professores (consulta rápida no tatame e destaque de comorbidades).
- **Backend API & Workers:** .NET (ASP.NET Core Web API, C#) + Background Jobs (ex: Hangfire ou Quartz.NET) para régua de cobrança e processamento assíncrono de webhooks.
- **Geração de PDF:** Engine server-side no .NET (ex: **QuestPDF** ou **Playwright/PuppeteerSharp** sobre template HTML/CSS) para reproduzir fielmente o layout da ficha oficial de 4 páginas.
- **Banco de Dados:** PostgreSQL (open-source, sem custo de licença), com isolamento lógico via `academy_id`.
- **Armazenamento de Arquivos:** Object Storage compatível com S3 (ex: Cloudflare R2, AWS S3 ou MinIO) para atestados médicos e PDFs assinados/arquivados.

---

## 3. Perfis de Acesso e Matriz de Permissões (RBAC)

Todos os registros pertencem a uma `academy_id`. Um mesmo usuário pode, no futuro, atuar em mais de uma academia via tabela de vínculo.

| Funcionalidade | Admin | Professor | Aluno |
| :--- | :---: | :---: | :---: |
| Gerenciar academia, modalidades, planos e preços | CRUD | — | — |
| Cadastrar/editar professores e vincular alunos ↔ professores | CRUD | — | — |
| Cadastrar/editar ficha de alunos | CRUD | Visualizar (seus alunos) | Visualizar (própria) |
| Marcar/editar destaque de comorbidades no aluno | CRUD | CRUD (seus alunos) | Visualizar (própria) |
| Visualizar/anexar atestado médico (PAR-Q) | CRUD | Visualizar (seus alunos) | Visualizar / Enviar (próprio) |
| Gerar/baixar PDF oficial da ficha | Sim | Sim (seus alunos) | Sim (própria) |
| Gerenciar cobranças, planos e baixa manual/isenção | CRUD | — | — |
| Visualizar status financeiro e boletos em aberto | Todos | Apenas seus alunos | Apenas próprios |
| Acessar dashboards financeiros e de alunos | Sim | — | — |
| Configurar régua de cobrança do bot (D-3, D0, D+3) | Sim | — | — |

---

## 4. Requisitos Funcionais (RF)

### Módulo 1 — Autenticação, Perfis, Personalização do Tenant e Estrutura Base
- **RF-01 (Autenticação e Sessão):** O sistema deve autenticar usuários (Admin, Professor, Aluno) via e-mail/CPF e senha com tokens JWT + Refresh Token, suportando recuperação de senha.
- **RF-02 (Gestão de Professores):** O Admin deve poder cadastrar, editar e inativar professores, associando-os às modalidades que lecionam.
- **RF-03 (Vínculo Aluno ↔ Professor):** O Admin deve poder vincular um ou mais professores a cada aluno (por modalidade ou vínculo direto), refletindo automaticamente na visão do Professor e do Aluno.
- **RF-04 (Preparação Multi-Academia):** Todas as entidades principais devem estar associadas a uma `Academy` (`academy_id`), garantindo isolamento de dados por escopo da academia nas consultas da API.
- **RF-26 (Personalização Visual / White-Label do Tenant):** O Admin deve poder configurar a identidade da sua academia (`name`, `slug`, `address_display`, `logo_url`, `icon_url`/favicon, `watermark_url`, `banner_url`, `primary_color`, `secondary_color`). O tema e as imagens do tenant devem ser aplicados dinamicamente na tela de login, no link público de matrícula (`/matricula/{slug}`), nos clientes Web/Mobile e no **template do PDF oficial da ficha (`RF-10`)**.
- **RF-27 (Foto de Perfil e Avatares Genéricos por Sexo e Categoria de Idade):** Alunos e Professores podem opcionalmente enviar uma foto de perfil (`avatar_url`). Na ausência de foto própria, o sistema deve exibir automaticamente um **avatar padrão conforme o sexo (`M`/`F`) e a categoria etária** calculada pela data de nascimento (ex: *Infantil/Kids*, *Juvenil*, *Adulto*, *Master*), além de variante específica para *Professor* e *Titular Anonimizado*.

### Módulo 2 — Ficha Completa do Aluno, PAR-Q, Termo, Link Público e PDF
Baseado na *Ficha de Cadastro — CT Michael Queixo JJ*:
- **RF-05 (Cadastro Completo do Aluno e Link Público de Matrícula):** O cadastro pode ser feito pelo Admin/recepção **ou** via **link público de matrícula** (ex: `/matricula/{academySlug}` no Web App Next.js) para preenchimento pelo próprio aluno ou responsável em casa ou em tablet no balcão. Deve armazenar:
  - Dados pessoais: Nome completo, CPF, data de nascimento, sexo (`M`/`F`), endereço completo, e-mail, telefone/WhatsApp, data de matrícula, status (`Ativo`, `Inativo`, `Trancado`).
  - Modalidades (seleção múltipla configurável pela academia; padrão: Jiu-Jitsu, Muay Thai, Capoeira, Kickboxing, Boxe, Crossfight, Judô, Karatê, Taekwondo, Funcional, Defesa Pessoal, Outras com campo descritivo).
  - Plano contratado: Tipo (`Mensal`, `Trimestral`, `Anual`), valor, dia de vencimento e forma de pagamento preferencial (`Boleto/Bolix`, `Pix`, `Cartão Recorrente`, `Cartão Presencial`, `Dinheiro`).
- **RF-06 (Declaração de Menor de Idade e Gestão Familiar 1:N):** Quando a idade calculada pela data de nascimento for inferior a 18 anos, o sistema deve exigir os dados do responsável legal (Nome completo, RG, CPF, telefone/WhatsApp) e o aceite da declaração de autorização de matrícula. **Um mesmo responsável pode gerenciar múltiplos dependentes (irmãos) sob o mesmo login/WhatsApp e, opcionalmente, também possuir seu próprio perfil de aluno**, alternando entre os perfis na interface Web e Mobile.
- **RF-07 (Questionário PAR-Q — 8 Perguntas):** O sistema deve registrar as respostas (`Sim`/`Não`) das 8 perguntas oficiais de prontidão para atividade física:
  1. Problema de coração ou pressão arterial exigindo supervisão de profissional de saúde?
  2. Dor no peito ao praticar atividades físicas?
  3. Desequilíbrio devido a tontura e/ou perda momentânea de consciência?
  4. Problema ósseo ou articular agravável pela atividade física?
  5. Uso atual de medicação contínua?
  6. Tratamento médico para pressão arterial ou problemas cardíacos?
  7. Tratamento ou cirurgia anterior que comprometa a prática de atividade física?
  8. Alguma outra razão pela qual a atividade física possa comprometer a saúde?
- **RF-08 (Atestado Médico Obrigatório — Lei RJ nº 6765/2014):** Se o aluno responder `Sim` a qualquer uma das 8 perguntas do PAR-Q, o sistema deve marcar automaticamente a pendência `medical_certificate_status = PENDING_UPLOAD`, exibir badge de alerta no perfil e permitir o upload (PDF/imagem) pelo aluno/responsável ou Admin, seguindo o fluxo `PENDING_UPLOAD` → `PENDING_REVIEW` → `APPROVED` / `REJECTED` (com campo opcional `valid_until`).
- **RF-09 (Termo de Responsabilidade Digital com Assinatura):** O sistema deve registrar o aceite do Termo de Responsabilidade (Lei nº 6765/2014) contendo local, data/hora (UTC + fuso), IP/User-Agent e **assinatura desenhada em tela (canvas salva em Object Storage)** do aluno e, quando menor, do responsável legal. Para alunos já matriculados anteriormente em papel, permite a flag `legacy_paper_signed = true`.
- **RF-10 (Geração de PDF Oficial):** O sistema deve gerar sob demanda um documento **PDF fiel ao layout oficial da ficha de 4 páginas** (Ficha de Cadastro + PAR-Q + Termo de Responsabilidade + imagens das assinaturas e dados preenchidos) para visualização em tela e impressão.
- **RF-11 (Marcação e Destaque de Comorbidades):** Professores e Admins devem poder registrar/marcar flags e observações de comorbidades ou restrições físicas no perfil do aluno, exibindo um **badge visual de destaque** na listagem e no detalhe do aluno.

### Módulo 3 — Gestão Financeira e Gateway de Pagamentos
- **RF-12 (Gestão de Planos e Assinaturas):** O Admin deve poder criar planos recorrentes (Mensal, Trimestral, Anual), configurar **multa e juros por atraso** da academia, e vincular planos a alunos com data de vencimento personalizada e suporte a descontos (ex: bolsa, irmãos/família).
- **RF-13 (Geração Automática de Cobranças — Boleto/Bolix, Pix e Cartão Recorrente):** O sistema deve integrar-se via API a um gateway brasileiro (Asaas ou Efí — usando abstração `IPaymentGateway`) suportando:
  - **Boleto / Bolix (Pix):** geração automática por ciclo com PDF do boleto, linha digitável, QR Code Pix e regras de multa/juros configuradas.
  - **Cartão de Crédito Recorrente Online:** checkout/tokenização via SDK ou link hospedado do gateway (sem trafegar/armazenar número de cartão no servidor .NET — mantendo conformidade PCI-DSS mínima).
- **RF-14 (Baixa Automática e Reconciliação via Webhook):** Ao receber confirmação de pagamento do gateway via webhook, o sistema deve atualizar o status da fatura para `PAID`, registrar data, valor original (`amount_cents`) e valor efetivamente pago (`paid_amount_cents`, refletindo eventuais juros/multa) e gravar log de auditoria.
- **RF-15 (Baixa Manual, Isenção e Cancelamento Automático ao Trancar/Inativar):** O Admin deve poder registrar pagamentos feitos presencialmente (maquininha de cartão, dinheiro ou Pix direto) ou isentar uma fatura com justificativa. **Ao alterar o status de um aluno para `Trancado` ou `Inativo`, o sistema deve cancelar automaticamente todas as cobranças futuras em aberto no gateway** e marcá-las como `CANCELED`.

### Módulo 4 — Bot de Cobrança Automatizada (Meta WhatsApp Cloud API)
- **RF-16 (Régua de Cobrança Configurável):** O Admin deve poder configurar os gatilhos de envio automático por academia (ex: **D-5** ou **D-3** antes do vencimento, **D0** no dia do vencimento e **D+3** após atraso).
- **RF-17 (Disparo Automático via Meta WhatsApp Cloud API):** Um job agendado no backend (.NET Worker) deve identificar cobranças elegíveis e disparar mensagens usando **templates aprovados na Meta WhatsApp Cloud API**, contendo: nome do aluno, valor, data de vencimento, link/PDF do boleto e linha digitável / Pix Copia e Cola.
- **RF-18 (Destinatário para Menores / Responsável):** Caso o aluno seja menor de 18 anos (ou possua responsável financeiro vinculado), o bot deve enviar automaticamente todas as mensagens de cobrança para o **WhatsApp do responsável legal**, identificando claramente a qual dependente a fatura se refere.
- **RF-19 (Histórico, Webhooks de Entrega e Reenvio):** O sistema deve ingerir webhooks da Meta Cloud API para rastrear o status real de cada disparo (`SENT`, `DELIVERED`, `READ`, `FAILED`, timestamp e motivo de erro) e permitir que o Admin dispare manualmente um reenvio de boleto/Pix para um aluno específico.

### Módulo 5 — Visões de Aluno, Professor e Dashboards do Admin
- **RF-20 (Área do Aluno — Web e Mobile):** O aluno deve poder consultar seu perfil, visualizar sua ficha completa (e baixar o PDF), ver qual(is) professor(es) estão vinculados a ele, acompanhar seu histórico financeiro e acessar/copiar boletos e Pix em aberto.
- **RF-21 (Área do Professor — Web e Mobile):** O professor deve poder listar seus alunos vinculados com filtros (em dia, inadimplente, com comorbidade, pendente de atestado), visualizar a ficha completa e boletos em aberto, e adicionar/editar o destaque de comorbidades.
- **RF-22 (Dashboards Administrativos — Desejável/Leve na v1):**
  - *Financeiro:* Receita prevista no mês vs. recebida, total em atraso (valor e nº de alunos), lista de próximos vencimentos e inadimplentes.
  - *Alunos:* Total de alunos ativos/inativos, distribuição por modalidade, alunos com atestado médico pendente e alunos com comorbidades sinalizadas.

### Módulo 6 — Conformidade LGPD, Exclusão de Dados e Política de Retenção
- **RF-23 (Exclusão de Matrícula / Direito à Eliminação — Art. 18, VI LGPD):** Alunos (ou responsáveis legais, no caso de menores) com matrícula cancelada/inativa podem solicitar a exclusão definitiva de seus dados pessoais diretamente pelo portal/app (ou via Admin). O sistema deve:
  - Revogar acessos e interromper imediatamente qualquer envio pelo bot do WhatsApp.
  - Excluir permanentemente arquivos no Object Storage (foto de perfil, atestado médico e imagens de assinatura) e apagar dados pessoais sensíveis (PAR-Q e comorbidades).
  - Anonimizar PII cadastral (`full_name` → `"Titular Anonimizado"`, `cpf`, `rg`, `address_json`, `email`, `phone` → `NULL`), preservando apenas a integridade contábil/fiscal das faturas já liquidadas pelo prazo legal mínimo (Art. 16, I LGPD).
- **RF-24 (Purga Automática de Alunos Inativos por Prazo Legal):** O sistema deve manter política configurável de retenção por academia (ex: purga automática de dados sensíveis de saúde após X meses de inatividade e anonimização/exclusão completa ao atingir o prazo legal máximo de guarda fiscal/civil, padrão **5 anos** após `inactivated_at`). Um **job agendado (.NET Worker)** deve varrer registros cujo `data_retention_until <= NOW()`, executar a purga/anonimização automática e gravar evidência sem PII em `LGPD_AUDIT_LOGS`.
- **RF-25 (Consentimento Específico e Exportação de Dados — Arts. 11, 14 e 18 LGPD):** O formulário de matrícula (admin e link público) deve coletar aceite versionado e destacado para: (a) tratamento de dados sensíveis de saúde (PAR-Q/atestado/comorbidades — Art. 11) e (b) tratamento de dados de crianças/adolescentes pelo responsável legal (Art. 14). O titular também deve poder exportar seus dados pessoais em PDF/JSON.

---

## 5. Regras de Negócio (RN)

- **RN-01 (Regra de Menor de Idade):** Aluno com `< 18 anos` na data da matrícula não pode concluir cadastro sem dados do responsável legal.
- **RN-02 (Regra Legal do PAR-Q):** Qualquer resposta `Sim` no PAR-Q ativa obrigatoriamente a pendência de atestado médico; todas `Não` dispensam atestado (Lei RJ nº 6765/2014).
- **RN-03 (Prevenção de Cobrança Duplicada):** O bot nunca deve disparar lembrete para faturas com status `Pago`, `Cancelado` ou `Isento`, nem reenviar o mesmo gatilho (`D-3`, `D0`, `D+3`) mais de uma vez para a mesma fatura.
- **RN-04 (Idempotência de Webhooks):** Eventos recebidos do gateway de pagamento devem ser processados de forma idempotente (chave única `external_event_id`) para evitar duplicidade de baixa ou erro em retentativas.
- **RN-05 (Acesso Restrito por Vínculo):** Um Professor só pode visualizar alunos vinculados a ele (ou às suas modalidades, conforme configuração da academia), nunca dados de outras academias.
- **RN-06 (Bloqueio de Exclusão com Matrícula Ativa & Guarda Fiscal):** O titular só pode acionar a auto-exclusão após a matrícula estar `INACTIVE`/`CANCELED`. Dados fiscais de faturas liquidadas (valores, datas, ID externo do gateway) são mantidos de forma anonimizada até o fim do prazo legal fiscal (5 anos), após o qual também são elegíveis para expurgo definitivo (Art. 16, I LGPD).

---

## 6. Requisitos Não-Funcionais (RNF)

- **RNF-01 (Segurança e LGPD — Dados Sensíveis):** Respostas do PAR-Q, atestados médicos e comorbidades são **dados pessoais sensíveis** sob a LGPD. Devem trafegar exclusivamente via HTTPS/TLS, ter controle estrito de RBAC, URLs pré-assinadas temporárias para acesso a PDFs/atestados e trilha de auditoria para alterações.
- **RNF-02 (Internacionalização — i18n Ready):** Toda a interface Web e Mobile deve usar arquivos de tradução (chaves de locale, ex: `pt-BR.json`) e o backend deve retornar códigos de erro/enums padronizados, permitindo ativar `en-US` futuramente sem reescrever telas.
- **RNF-03 (Arquitetura de Integrações Desacoplada):** O gateway de pagamento (`IPaymentGateway`) e o provedor de mensagens (`INotificationChannel`) devem ser abstraídos por interfaces no backend .NET, permitindo trocar Asaas ↔ Efí ou provedor de WhatsApp sem alterar regras de negócio.
- **RNF-04 (Confiabilidade do Job de Cobrança):** O agendador de cobranças deve suportar retries com backoff exponencial e dead-letter/alertas em caso de falha na API do gateway ou do WhatsApp.
- **RNF-05 (Desempenho):** Endpoints de listagem e dashboards devem responder em `< 500ms` (p95) para academias de até 2.000 alunos; geração do PDF da ficha em `< 3s`.

---

## 7. Modelo de Dados Conceitual (PostgreSQL)

```mermaid
erDiagram
    ACADEMIES ||--o{ USERS : has
    ACADEMIES ||--o{ MODALITIES : offers
    ACADEMIES ||--o{ PLANS : defines
    USERS ||--o| STUDENTS : "self_profile (optional)"
    USERS ||--o{ STUDENTS : "guardian_of (0..N dependents)"
    USERS ||--o| TEACHERS : "is (role=Teacher)"
    STUDENTS ||--o{ STUDENT_MODALITIES : enrolls
    MODALITIES ||--o{ STUDENT_MODALITIES : includes
    STUDENTS ||--o{ STUDENT_TEACHERS : assigned_to
    TEACHERS ||--o{ STUDENT_TEACHERS : coaches
    STUDENTS ||--o{ PARQ_FORMS : submits
    STUDENTS ||--o{ COMORBIDITY_FLAGS : has_alerts
    STUDENTS ||--o{ SUBSCRIPTIONS : subscribes
    PLANS ||--o{ SUBSCRIPTIONS : template_for
    SUBSCRIPTIONS ||--o{ INVOICES : generates
    INVOICES ||--o{ NOTIFICATION_LOGS : triggers
```

**Principais campos e regras de modelagem:**
- `ACADEMIES`: `id`, `name`, `slug` *(unique — usado em `/matricula/{slug}`)*, `address_display`, `logo_url`, `icon_url`, `watermark_url`, `banner_url`, `primary_color`, `secondary_color`, `default_retention_days`, `created_at`.
- `USERS`: `id`, `academy_id`, `email` (unique por academia), `cpf`, `rg`, `phone_whatsapp`, `avatar_url` *(nullable)*, `password_hash`, `role` (`ADMIN`, `TEACHER`, `MEMBER`), `created_at`. Um `USER` com papel `MEMBER` pode ter seu próprio registro em `STUDENTS` (`user_id`) **e/ou** atuar como responsável legal/financeiro de vários dependentes (`STUDENTS.guardian_user_id`).
- `STUDENTS`: `id`, `academy_id`, `user_id` *(nullable para menores sem login próprio)*, `guardian_user_id` *(nullable; obrigatório se `< 18 anos`)*, `full_name`, `cpf` *(unique por academia quando não nulo)*, `birth_date`, `sex`, `avatar_url` *(nullable — fallback automático por `sex` + faixa etária)*, `address_json`, `email` *(nullable para menores)*, `phone`, `enrollment_date`, `status` (`ACTIVE`, `PAUSED`, `INACTIVE`, `ANONYMIZED`), `inactivated_at`, `deletion_requested_at`, `anonymized_at`, `data_retention_until`, `lgpd_consent_accepted_at`, `lgpd_consent_version`, `medical_certificate_status` (`NOT_REQUIRED`, `PENDING_UPLOAD`, `PENDING_REVIEW`, `APPROVED`, `REJECTED`), `medical_certificate_url`, `medical_certificate_valid_until`, `legacy_paper_signed`, `waiver_accepted_at`, `waiver_ip`, `waiver_student_signature_url`, `waiver_guardian_signature_url`.
- `LGPD_AUDIT_LOGS`: `id`, `academy_id`, `subject_student_id` *(UUID sem PII)*, `action` (`CONSENT_GRANTED`, `EXPORT_REQUESTED`, `DELETION_REQUESTED`, `HEALTH_DATA_PURGED`, `PII_ANONYMIZED`, `RETENTION_AUTO_PURGE`), `performed_by_role`, `executed_at`.
- `PARQ_FORMS`: `id`, `student_id`, `q1_heart_bp` ... `q8_other_reason` (boolean), `has_positive_answer` (boolean), `location`, `signed_at`.
- `COMORBIDITY_FLAGS`: `id`, `student_id`, `created_by_user_id`, `title`, `description`, `severity` (`INFO`, `ATTENTION`, `CRITICAL`), `is_active`, `created_at`.
- `SUBSCRIPTIONS`: `id`, `academy_id`, `student_id`, `plan_id`, `payment_method` (`BOLETO_BOLIX`, `PIX`, `CREDIT_CARD_RECURRING`, `POS_CARD`, `CASH`), `external_subscription_id`, `amount_cents`, `discount_cents`, `due_day`, `fine_percent`, `interest_percent_month`, `status` (`ACTIVE`, `PAUSED`, `CANCELED`).
- `INVOICES`: `id`, `academy_id`, `subscription_id`, `student_id`, `external_charge_id`, `amount_cents`, `paid_amount_cents`, `due_date`, `status` (`PENDING`, `PAID`, `OVERDUE`, `CANCELED`, `WAIVED`), `boleto_url`, `boleto_barcode`, `pix_copy_paste`, `paid_at`, `canceled_reason`.
- `NOTIFICATION_LOGS`: `id`, `invoice_id`, `recipient_phone`, `trigger_type` (`D_MINUS_3`, `D_ZERO`, `D_PLUS_3`, `MANUAL_RESEND`), `external_message_id`, `status` (`QUEUED`, `SENT`, `DELIVERED`, `READ`, `FAILED`), `error_message`, `sent_at`.

---

## 8. Arquitetura de Alto Nível e Fluxo do Bot de Cobrança

```mermaid
flowchart LR
    Web["Web App (Next.js / React)"] --> API[".NET Web API"]
    Mobile["Mobile App (React Native)"] --> API
    PublicForm["Link Público de Matrícula (Next.js)"] --> API
    API --> DB[("PostgreSQL")]
    API --> Storage[("Object Storage S3/R2")]
    API --> PDF["PDF Generator (Ficha Oficial 4 pág.)"]
    API --> Worker["Background Worker (Hangfire/Quartz)"]
    Worker --> Gateway["Payment Gateway (Asaas / Efí)"]
    Worker --> WA["Meta WhatsApp Cloud API"]
    Gateway -- "Webhook (Pago / Vencido / Cancelado)" --> API
    WA -- "Webhook (Entregue / Lido / Falha)" --> API
```

### Sequência da Cobrança Automatizada
```mermaid
sequenceDiagram
    participant Job as Worker (.NET)
    participant DB as PostgreSQL
    participant GW as Gateway (Asaas/Efí)
    participant WA as Meta WhatsApp Cloud API
    participant Dest as Aluno ou Responsável

    Job->>DB: Busca assinaturas ativas próximas do vencimento
    Job->>GW: Cria cobrança Boleto/Bolix (idempotente, com multa/juros)
    GW-->>Job: Retorna PDF URL, linha digitável e Pix
    Job->>DB: Salva Invoice (status = PENDING)
    Job->>WA: Dispara template aprovado D-3 para telefone do aluno/responsável
    WA-->>Dest: Mensagem no WhatsApp com boleto/Pix
    WA->>Job: Webhook status (DELIVERED / READ / FAILED)
    Dest->>GW: Realiza pagamento (Boleto ou Pix)
    GW->>Job: Webhook PAYMENT_CONFIRMED (valor pago + taxa)
    Job->>DB: Atualiza Invoice (status = PAID, paid_amount_cents)
```

---

## 9. Decisões Padrão Assumidas para v1 (Propostas do Arquiteto)

As decisões abaixo foram assumidas para manter a v1 enxuta e podem ser ajustadas antes do plano de implementação:
1. **Credenciais de Integração na v1 (Single-Academy Live):** Embora o banco já nasça com `academy_id` em todas as tabelas, na v1 as credenciais de Gateway e Meta WhatsApp ficam em configuração de ambiente para uma única academia (CT Michael Queixo JJ). Armazenamento criptografado por tenant (`academy_integrations`) e roteamento multi-tenant de webhooks entram na v2.
2. **Gateway Inicial Sugerido:** Começar implementando o adapter do **Asaas** (pela API madura de assinaturas Boleto/Bolix + Cartão recorrente e sandbox rápido), mantendo a interface `IPaymentGateway` desacoplada para adicionar Efí se desejar.
3. **Web App em Next.js:** Recomendado justamente por já cobrir o **link público de matrícula** (`/matricula/{academySlug}`) com carregamento rápido/SEO + o painel autenticado de Admin, Professor e Aluno.
4. **Fluxo do Atestado Médico (RF-08):** Pendência de atestado exibe **badge de alerta** (não bloqueia matrícula) com ciclo `PENDING_UPLOAD` → `PENDING_REVIEW` → `APPROVED`/`REJECTED` e campo opcional `valid_until`.
5. **Alunos Legados (Ficha em Papel):** Suporte à flag `legacy_paper_signed = true` para migrar alunos antigos que já assinaram a ficha física sem exigir nova assinatura digital no dia 1.
6. **App Mobile v1:** Operação online-first (sem sync offline complexo) e notificações financeiras concentradas no WhatsApp (push notifications FCM/APNs entram na v2).

---

## 10. Apêndice — Referência da Ficha Oficial (4 Páginas)

Baseado no documento original `Ficha cadastro Michael Queixo BJJ.pdf` (CT Michael Queixo JJ — Alameda São Boa Ventura, 19, Fonseca, Niterói/RJ):
- **Página 1 (Ficha de Cadastro):** Nome Completo, CPF, Data de Nascimento, Endereço, E-Mail, Telefone, Data de Matrícula, Sexo (`M`/`F`), Modalidades (`Jiu-Jitsu`, `Muay Thai`, `Capoeira`, `Kickboxing`, `Boxe`, `Crossfight`, `Judô`, `Karatê`, `Taekwondo`, `Funcional`, `Defesa Pessoal`, `Outras`), Tipo de Plano (`Anual`, `Mensal`, `Trimestral`), Forma de Pagamento, Declaração para Menores de Idade (*"Eu, [Nome], RG [RG], CPF [CPF], responsável pelo menor [Nome do Menor], realizo a matrícula do mesmo nesta academia e declaro que o menor está em plena condição física e mental para prática de esportes"*), Assinatura do responsável e Assinatura do aluno(a).
- **Páginas 2 e 3 (PAR-Q):** 8 perguntas de Sim/Não (listadas em RF-07), Local, Data, Assinatura do aluno(a) e Assinatura do responsável.
- **Página 4 (Termo de Responsabilidade — Lei Estadual RJ nº 6765 de 05/05/2014):** Texto integral dos Arts. 1º, 2º (com parágrafo único exigindo atestado médico arquivado no prontuário para qualquer resposta positiva) e 3º, seguido de Local, Data, Assinatura do responsável e Assinatura do aluno(a).
