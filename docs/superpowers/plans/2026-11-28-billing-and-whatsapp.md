# DojoMaster — Plan 2: Billing Engine (Asaas), WhatsApp Bot (Meta Cloud API) & Admin Dashboards

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Implement the complete Brazilian recurring billing engine (Plans, Subscriptions, Invoices, Asaas Boleto/Bolix + Recurring Credit Card + Idempotent Webhooks + automatic cancellation on Pause/Inactive), Meta WhatsApp Cloud API automated billing bot (D-3/D0/D+3 with guardian routing and delivery webhooks), Student/Teacher financial visibility, and Admin Financial & Student Dashboards on top of the 4-project Clean Architecture (`Domain`, `Services`, `Infrastructure`, `Api`).

**Architecture:** Strictly preserves the 4-project Clean Architecture (`DojoMaster.Domain` zero deps -> `DojoMaster.Services` explicit repositories + `IUnitOfWork` + `IPaymentGateway` + `IWhatsAppClient` -> `DojoMaster.Infrastructure` EF Core 9 + Npgsql + HttpClient adapters + BackgroundService workers -> `DojoMaster.Api` thin `[ApiController]` controllers). All external gateways (`IPaymentGateway`, `IWhatsAppClient`) are mocked/faked in integration tests so the full test suite runs deterministically in <5s.

**Tech Stack:** .NET 9, ASP.NET Core Controllers, EF Core 9 + PostgreSQL 17 (`Npgsql`), `HttpClientFactory` (Asaas v3 & Meta WhatsApp Cloud API v21.0), `BackgroundService` (`PeriodicTimer`), xUnit + `WebApplicationFactory` + SQLite in-memory.

**Spec:** `docs/superpowers/specs/2026-11-27-dojo-master-srs.md` (RF-12..RF-22, RN-03, RN-04, RNF-03, RNF-04)

## Global Constraints
- **Clean Architecture Boundaries:** `DojoMaster.Domain` has zero NuGet refs; `DojoMaster.Services` has zero EF Core / ASP.NET / HttpClient concrete refs; `DojoMaster.Api` Controllers never touch `AppDbContext`.
- **Language & i18n-ready (RNF-02):** All API errors return `ApiError(ErrorCode, Message)` in `pt-BR`.
- **Logical Multi-Tenancy (RF-04):** `Plan`, `Subscription`, `Invoice`, `BillingNotificationRule`, `NotificationLog` all carry `AcademyId` with EF Core global query filters.
- **Idempotency & Anti-Duplication (RN-03, RN-04):** Gateway webhooks are deduplicated via unique `WebhookEvent.ExternalEventId`; WhatsApp triggers never fire for `Paid`/`Canceled`/`Waived` invoices and never fire the same `(InvoiceId, TriggerType)` twice.

## Review Focus
1. **Auto-cancel open future invoices on `Paused`/`Inactive` (`RF-15`):** Changing student status to `Paused` or `Inactive` cancels open future `Pending` invoices both in `IPaymentGateway` and in PostgreSQL (`Status = Canceled`) while leaving already `Paid` invoices intact (Task 1).
2. **Webhook idempotency & fine/interest reconciliation (`RF-14`, `RN-04`):** Sending the same `PAYMENT_CONFIRMED` webhook twice processes it once and stores both original `AmountCents` and `PaidAmountCents` (with fine/interest) (Task 2).
3. **Minor guardian routing & no duplicate WhatsApp sends (`RF-18`, `RN-03`):** Billing bot routes minor invoices to `GuardianUser.PhoneWhatsapp`, skips `Paid`/`Canceled`/`Waived`, and never sends `D_MINUS_3` twice for the same invoice (Task 3).
4. **Teacher/Member financial isolation (`RF-20`, `RF-21`, `RN-05`):** Teachers only see financial status/open invoices for their assigned students; Guardians see financial history across themselves + all minor dependents (Task 2).
5. **Dashboard financial accuracy (`RF-22`):** Financial dashboard accurately aggregates monthly expected (`Pending` + `Paid` + `Overdue` due in month, excluding `Canceled`/`Waived`) vs. received (`PaidAmountCents`), overdue totals, and student modality/health counts (Task 4).

---

### Task 1: Plans, Subscriptions, Invoices, `IPaymentGateway` & Auto-Cancel on Pause/Inactive (RF-12, RF-15)
- Domain entities/enums (`Plan`, `Subscription`, `Invoice`, `WebhookEvent`, `SubscriptionStatus`, `InvoiceStatus`)
- Repositories (`IPlanRepository`, `ISubscriptionRepository`, `IInvoiceRepository`, `IWebhookEventRepository`) + EF implementations + migration
- `IPaymentGateway` abstraction + `FakePaymentGateway` default for dev/tests
- `PlanService`, `SubscriptionService`, `InvoiceService` (manual write-off & waive) + `StudentService.UpdateStatusAsync` auto-canceling open future `Pending` invoices via `IPaymentGateway` when student transitions to `Paused` or `Inactive`
- Classic Controllers: `PlansController`, `SubscriptionsController`, `InvoicesController`
- Integration tests in `Billing/PlansAndSubscriptionsTests.cs`

### Task 2: Asaas Adapter, Idempotent Webhooks & Student/Teacher Financial Views (RF-13, RF-14, RF-20, RF-21, RN-04)
- `AsaasPaymentGateway` (`HttpClient` adapter for Asaas v3: create customer, create Boleto/Bolix charge with fine/interest, create recurring credit card subscription, cancel charge)
- `PaymentWebhookService` + `WebhooksController` (`POST /api/webhooks/asaas` with token verification + `WebhookEvent` idempotency + `PaidAmountCents` reconciliation + `Overdue` updates)
- Enrich `GET /api/me/profiles` (`RF-20`: financial summary + invoice list with boleto/Pix fields) and `GET /api/teacher/students` + `GET /api/students/{id}` (`RF-21`: `IsUpToDate`, `OpenInvoicesCount`, `OverdueInvoicesCount`, open invoices)
- Integration tests in `Billing/WebhooksAndFinancialViewsTests.cs`

### Task 3: Meta WhatsApp Cloud API Billing Bot, Configurable Cadence & Delivery Webhooks (RF-16..RF-19, RN-03)
- Domain entities/enums (`BillingNotificationRule`, `NotificationLog`, `NotificationTriggerType`, `NotificationStatus`)
- Repositories (`INotificationRuleRepository`, `INotificationLogRepository`) + EF implementations + migration
- `IWhatsAppClient` + `MetaWhatsAppClient` (Graph API v21.0 template messages) + `BillingNotificationService` + `BillingNotificationWorker`
- Guardian phone routing for minors (`RF-18`), anti-duplication `(InvoiceId, TriggerType)` (`RN-03`), manual resend (`RF-19`), and Meta delivery status webhook (`GET/POST /api/webhooks/whatsapp`)
- Classic Controller: `NotificationsController`
- Integration tests in `Notifications/WhatsAppBillingBotTests.cs`

### Task 4: Admin Financial & Student Dashboards (RF-22)
- `DashboardService` + `DashboardController` (`GET /api/dashboard/financial?year=&month=`, `GET /api/dashboard/students`, policy `"AdminOnly"`)
- Integration tests in `Dashboards/AdminDashboardTests.cs`
