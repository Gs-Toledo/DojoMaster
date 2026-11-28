# Requisitos & Regras de Negócio — DojoMaster (v1)

Resumo executivo do escopo funcional e das principais regras de negócio implementadas na **v1** do DojoMaster.

---

## 1. Perfis de Acesso (RBAC)

| Perfil | Escopo |
|---|---|
| **`Admin`** | Gestão completa da academia: dashboards, alunos, professores, modalidades, planos, assinaturas, cobranças, régua WhatsApp, revisão de atestados médicos e branding white-label. |
| **`Teacher`** | Visualização dos alunos vinculados às suas turmas/modalidades, status financeiro para controle de acesso ao tatame e gestão de marcações de comorbidades. |
| **`Member`** | Acesso ao portal do Aluno/Responsável: alternância entre seu próprio perfil e dependentes menores (`1:N`), acompanhamento financeiro (Pix/Boleto), envio de atestado médico e download da ficha em PDF. |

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
- **Comorbidades:** Professores e Admins podem registrar alertas de saúde por aluno com níveis de severidade (`Info`, `Attention`, `Critical`) para destaque visual no tatame.

---

## 4. Motor Financeiro (Asaas)

- Suporte a planos mensais/recorrentes e formas de pagamento **Boleto/Bolix** (com multa e juros configuráveis), **Pix** e **Cartão Recorrente**.
- Suporte a baixa manual (`pay-manual`) e isenção (`waive`) pelo Admin, cancelando cobranças pendentes no gateway quando aplicável.
- **Webhooks idempotentes:** Processamento seguro de eventos do Asaas sem duplicar transições ou sobrescrever estados finais.
- **Trancamento / Inativação:** Ao alterar o status do aluno para `Paused` ou `Inactive`, todas as cobranças em aberto vinculadas são canceladas automaticamente para evitar cobranças indevidas.

---

## 5. Bot de Cobrança (Meta WhatsApp Cloud API)

- Régua configurável por academia (padrão `D-3`, `D0`, `D+3`).
- **Roteamento de menores:** Notificações financeiras de alunos menores de idade são roteadas automaticamente para o WhatsApp do responsável legal.
- **Prevenção de duplicidade:** Controle por fatura + regra + data para evitar disparos repetidos, mantendo opção de reenvio manual pelo Admin.
- **Webhooks de entrega:** Validação de assinatura HMAC-SHA256 (`X-Hub-Signature-256`) e atualização monotônica de status (`Sent` → `Delivered` → `Read` / `Failed`).

---

## 6. Roadmap (v2+)

As evoluções planejadas estão registradas nas [Issues do repositório](https://github.com/Gs-Toledo/DojoMaster/issues):
- Controle de Graduações (faixas, graus e exames de faixa)
- Aplicativo Mobile (React Native / Expo)
- Switch de Idioma (`PT-BR` ↔ `EN-US`)
- Controle de Frequência e Check-in nas Aulas
- Multi-Academia SaaS com credenciais criptografadas por tenant
- Storage S3/Cloudflare R2 em produção e adapter Efí (Bolix)
