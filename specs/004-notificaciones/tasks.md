---
description: "Task list for implemented feature 004-notificaciones"
---

# Tasks: Notificaciones y Comprobantes por Correo (Resend)

**Input**: Design documents from `/specs/004-notificaciones/`
**Prerequisites**: plan.md, spec.md, research.md, data-model.md, contracts/api-contract.md

## Phase 1: Setup & Foundational

- [x] T001 Model `NotificationDelivery` and `NotificationIncident` with masked recipient helpers in src/DMGoTravel.Domain/Modules/Notifications/NotificationDelivery.cs and src/DMGoTravel.Domain/Modules/Notifications/NotificationIncident.cs
- [x] T002 [P] Define `INotificationRepository`, `IEmailSender`, and `IDevEmailTokenStore` ports in src/DMGoTravel.Application/Common/Interfaces/INotificationRepository.cs and src/DMGoTravel.Application/Common/Interfaces/IDevEmailTokenStore.cs
- [x] T003 Configure EF Core mappings and migrations in src/DMGoTravel.Infrastructure/Persistence/Configurations/NotificationConfiguration.cs and src/DMGoTravel.Infrastructure/Persistence/Repositories/NotificationRepository.cs

---

## Phase 2: User Story 1 - Comprobante por correo tras pago confirmado (Priority: P1) 🎯 MVP

**Goal**: Queue and dispatch payment receipts via Resend outbox without blocking or reverting confirmed payments.

**Independent Test**: Run `Phase6IntegrationsTests` and verify receipt outbox enqueue and dispatch.

- [x] T004 [P] [US1] Implement `ResendHttpEmailSender` (with simulated local fallback) in src/DMGoTravel.Infrastructure/Integrations/ResendHttpEmailSender.cs
- [x] T005 [US1] Implement `ReservationEmailNotifier` for payment receipts and refund/cancellation notices in src/DMGoTravel.Application/Features/Notifications/ReservationEmailNotifier.cs
- [x] T006 [US1] Implement `NotificationDispatchWorker` (`BackgroundService`) with retry scheduling and register in src/DMGoTravel.Infrastructure/Services/NotificationDispatchWorker.cs and src/DMGoTravel.Infrastructure/DependencyInjection.cs

---

## Phase 3: User Story 2 - Avisos operativos, incidencias y reenvío manual (Priority: P2)

**Goal**: Ingest Svix-verified Resend webhooks, expose masked admin incidents, and allow single audited manual resends.

**Independent Test**: Run `Phase6IntegrationsTests` for Resend webhook bounce, incident masking, and resend idempotency.

- [x] T007 [US2] Implement `ProcessResendWebhookCommand` with Svix verification and `ProcessedWebhookEvent` deduplication in src/DMGoTravel.Application/Features/Webhooks/ProcessResendWebhookCommand.cs
- [x] T008 [US2] Implement `NotificationHandlers` (list/get incidents, audited manual resend) and `NotificationDtos` in src/DMGoTravel.Application/Features/Notifications/NotificationHandlers.cs
- [x] T009 [US2] Expose `POST /api/v1/webhooks/resend` and `/api/v1/admin/notification-*` endpoints in src/DMGoTravel.Api/Endpoints/WebhookEndpoints.cs and src/DMGoTravel.Api/Endpoints/AdminNotificationEndpoints.cs
- [x] T010 [P] [US2] Build admin notification incidents UI in frontend-peru-premium/src/pages/admin/AdminReportsAndOperations.tsx

---

## Phase 4: User Story 3 - Contratos de avisos transversales `004-C` (Priority: P2)

**Goal**: Support identity verification, password reset, email change, refund, and admin cancellation notifications with dev token inspection in local mode.

**Independent Test**: Run `Phase6DomainTests`, `Phase6IntegrationsTests`, and `ProfileSliceTests`.

- [x] T011 [P] [US3] Implement `DevEmailTokenStore` for non-credential local/integration verification in src/DMGoTravel.Infrastructure/Services/DevEmailTokenStore.cs
- [x] T012 [P] [US3] Verify notification domain rules, bounce incidents, masked emails, and resend flow in tests/DMGoTravel.Domain.Tests/Phase6DomainTests.cs and tests/DMGoTravel.Api.IntegrationTests/Phase6IntegrationsTests.cs

---

## Dependencies & Execution Order

- **Phase 1 (Foundational)** → **US1 (P1)** → **US2 (P2)** & **US3 (P2)**.
- All 12 tasks are verified implemented in the current codebase (`12/12` complete).
