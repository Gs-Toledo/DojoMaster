# Fluxo de Onboarding em Lote (Excel) & Troca Obrigatória de Senha no Primeiro Login

Este documento detalha o desenho técnico do fluxo de **importação de alunos via Excel (`.xlsx`)** combinado com a **geração de senha inicial/temporária e troca obrigatória no primeiro acesso** ([Issues #17](https://github.com/Gs-Toledo/DojoMaster/issues/17) e [#18](https://github.com/Gs-Toledo/DojoMaster/issues/18)), servindo como guia de estudo, implementação e evolução de segurança.

---

## 1. Problema que este fluxo resolve

Na implantação inicial de uma academia no DojoMaster, o administrador já possui dezenas ou centenas de alunos em planilhas. Pedir para todos preencherem o formulário público do zero atrasa o Go-Live. Por outro lado, criar contas em lote com uma senha conhecida pelo Admin exige um mecanismo seguro que force o usuário a definir sua própria senha pessoal no primeiro acesso.

---

## 2. Fluxo Ponta a Ponta

```mermaid
sequenceDiagram
    actor Admin
    participant Web as Web App (/admin/students)
    participant Api as DojoMaster.Api (.NET 9)
    participant Db as PostgreSQL
    actor Aluno as Aluno / Responsável

    Admin->>Web: Clica em "Baixar Template Excel"
    Web->>Api: GET /api/students/import-template
    Api-->>Web: Arquivo .xlsx (aba Alunos + Instruções)

    Admin->>Web: Preenche planilha e faz upload
    Web->>Api: POST /api/students/import?dryRun=true
    Api-->>Web: Prévia (válidos, duplicados, erros por linha)

    Admin->>Web: Confirma importação (ConfirmDialog)
    Web->>Api: POST /api/students/import?dryRun=false
    Api->>Db: Cria Users (MustChangePassword=true, PasswordHash=BCrypt) + Students
    Api-->>Web: Relatório final de importação

    Aluno->>Web: Faz login com e-mail/CPF + senha inicial
    Web->>Api: POST /api/auth/login
    Api-->>Web: JWT + RefreshToken
    Web->>Api: GET /api/auth/me
    Api-->>Web: CurrentUserDto (mustChangePassword: true)

    Web-->>Aluno: Redireciona obrigatoriamente para /primeiro-acesso
    Aluno->>Web: Informa senha atual + nova senha pessoal
    Web->>Api: POST /api/auth/change-initial-password
    Api->>Db: Atualiza PasswordHash, MustChangePassword=false, revoga refresh tokens antigos
    Api-->>Web: Novos tokens + CurrentUserDto (mustChangePassword: false)
    Web-->>Aluno: Libera acesso ao Portal (/portal)
```

---

## 3. Importação via Excel (`.xlsx`)

### 3.1 Estrutura do Template (`GET /api/students/import-template`)
Gerado dinamicamente (ex: `ClosedXML`) contendo duas abas:
1. **`Alunos`:** cabeçalhos padronizados + 1 linha de exemplo comentada:
   - `NomeCompleto` *(obrigatório)*
   - `CPF` *(opcional para menores; validado e normalizado para 11 dígitos)*
   - `DataNascimento` *(formato `DD/MM/AAAA`)*
   - `Sexo` *(`M` ou `F`)*
   - `Email` *(sanitizado e validado)*
   - `WhatsApp` *(DDD + número)*
   - `Modalidades` *(separadas por vírgula, ex: `Jiu-Jitsu, Muay Thai`)*
   - `Plano` *(nome do plano já cadastrado na academia)*
   - `FormaPagamento` *(`Pix`, `BoletoBolix`, `CreditCardRecurring`, `PosCard`, `Cash`)*
   - `DiaVencimento` *(`1..28`)*
   - `BolsistaOuIsento` *(`Sim` / `Nao`)*
   - `ResponsavelNome`, `ResponsavelCPF`, `ResponsavelEmail`, `ResponsavelWhatsApp` *(obrigatórios quando `< 18` anos)*
2. **`Instrucoes`:** regras de preenchimento, valores aceitos em cada coluna e lista de modalidades/planos ativos da academia atual.

### 3.2 Validação em Duas Etapas (`dryRun`)
- **`dryRun=true` (Prévia):** lê todas as linhas sem gravar no banco e retorna:
  - `totalRows`, `validCount`, `skippedDuplicateCount`, `errorCount`
  - `rows[]` com número da linha, status (`Valid`, `Duplicate`, `Error`) e lista de mensagens claras por coluna.
- **`dryRun=false` (Execução):** grava apenas linhas válidas dentro de transação controlada (ou por lote), ignorando duplicatas já existentes por CPF/e-mail na mesma academia (idempotência).

---

## 4. Estratégia de Senha Inicial & Troca Obrigatória

### 4.1 Modelo de Dados (`User`)
Adicionar à entidade `User`:
- `MustChangePassword` (`bool`, padrão `false`; marcado `true` quando criado por Admin ou importação Excel).
- `PasswordChangedAtUtc` (`DateTime?`, atualizado a cada troca bem-sucedida).

### 4.2 Como definir a senha inicial com segurança
Duas opções possíveis (recomendada a **Opção A** para maior segurança, ou **Opção B** para onboarding assistido no tatame):

| Opção | Como funciona | Prós | Cuidados de Segurança |
|---|---|---|---|
| **A. Senha temporária aleatória por usuário (Recomendada)** | Sistema gera uma senha temporária aleatória (ex: 10 caracteres) e envia via `IEmailSender` (ou exibe uma única vez no relatório pós-importação). | Nenhuma senha previsível ou compartilhada entre alunos. | Nunca persistir a senha em texto puro no banco — apenas `BCrypt.HashPassword`. |
| **B. Senha padrão derivada/configurada** *(ex: primeiros 6 dígitos do CPF + data ou código da academia)* | Fácil de comunicar presencialmente na recepção no dia do lançamento. | Zero atrito para alunos sem acesso imediato ao e-mail. | **Exige obrigatoriamente** `MustChangePassword = true` + expiração/rate limiting no login para impedir acesso indevido por terceiros. |

### 4.3 Regras de Enforcement (Backend + Frontend)
1. **No Backend (defesa em profundidade):**
   - Emitir claim `must_change_password: "true"` no JWT enquanto o usuário não trocar a senha.
   - Um filtro/policy global (ou middleware) bloqueia endpoints de negócio retornando `403` com `ApiError("PASSWORD_CHANGE_REQUIRED", "É necessário alterar sua senha inicial antes de continuar.")`, liberando apenas:
     - `GET /api/auth/me`
     - `POST /api/auth/change-initial-password`
     - `POST /api/auth/refresh` / logout
   - Ao executar `POST /api/auth/change-initial-password`:
     - Sanitizar senha atual e nova senha (`SanitizeInput`).
     - Validar senha atual com `BCrypt.Verify`.
     - **Proibir que a nova senha seja igual à senha temporária.**
     - Exigir complexidade mínima (ex: mínimo 8 caracteres, letra e número).
     - Atualizar `PasswordHash`, definir `MustChangePassword = false`, registrar `PasswordChangedAtUtc = DateTime.UtcNow`.
     - **Revogar todos os refresh tokens anteriores** do usuário e emitir um novo par JWT + Refresh Token sem a restrição.
2. **No Frontend (Web e Mobile):**
   - Após login ou `refreshCurrentUser()`, se `user.mustChangePassword === true`, redirecionar automaticamente para `/primeiro-acesso` impedindo navegação para `/portal`, `/teacher` ou `/admin` até concluir a troca.
   - Limpar o cache do TanStack Query (`queryClient.clear()`) após a conclusão.

---

## 5. Pontos de Estudo & Evolução Futura

- **Magic Link / Convite por E-mail (evolução da Opção A):** em vez de gerar senha temporária, enviar um link de ativação com token SHA-256 de uso único (expiração de 48h) onde o aluno já cria sua senha definitiva na primeira tela.
- **Reenvio de convite pelo Admin:** botão na listagem `/admin/students` para alunos que ainda estão com `MustChangePassword = true` (ou que ainda não fizeram o primeiro acesso).
- **Auditoria de acesso inicial:** indicador no painel administrativo mostrando quantos alunos importados já ativaram a conta.
