---
description: "Task list for implemented feature 002-pagos"
---

# Tasks: Pagos Electrónicos Culqi, Confirmación y Devoluciones

**Input**: Design documents from `/specs/002-pagos/`
**Prerequisites**: plan.md, spec.md, research.md, data-model.md, contracts/api-contract.md

## Phase 1: Setup & Foundational

- [x] T001 Define payment and refund ports (`IPaymentGateway`, `IRefundGateway`, `IPaymentRepository`, `IRefundRepository`) in src/DMGoTravel.Application/Common/Interfaces/IPaymentGateway.cs and src/DMGoTravel.Application/Common/Interfaces/IRefundGateway.cs
- [x] T002 [P] Model `PaymentAttempt`, `PaymentStatus`, `PaymentMethod`, `ExternalPayment`, `ProcessedWebhookEvent`, and `RefundCase` in src/DMGoTravel.Domain/Modules/Payments/PaymentAttempt.cs and src/DMGoTravel.Domain/Modules/Payments/RefundCase.cs
- [x] T003 Configure EF Core mappings, unique webhook/transaction indexes, and migrations in src/DMGoTravel.Infrastructure/Persistence/Configurations/PaymentsConfiguration.cs and src/DMGoTravel.Infrastructure/Persistence/Migrations/20261123220300_AddPhase6ExternalIntegrations.cs
- [x] T004 [P] Implement `PaymentRepository` and `RefundRepository` in src/DMGoTravel.Infrastructure/Persistence/Repositories/PaymentRepository.cs and src/DMGoTravel.Infrastructure/Persistence/Repositories/RefundRepository.cs

---

## Phase 2: User Story 1 - Pagar reserva propia mediante Culqi (Priority: P1) 🎯 MVP

**Goal**: Enable authenticated owners to pay `pending` reservations via Culqi card or Yape using backend-calculated `PEN` amounts with countdown UI.

**Independent Test**: Run `ReservationPaymentMethodsTests` and `booking-and-checkout-flow.spec.ts`.

- [x] T005 [P] [US1] Implement `CulqiHttpPaymentGateway` and `SimulatedPaymentGateway` in src/DMGoTravel.Infrastructure/Payments/CulqiHttpPaymentGateway.cs and src/DMGoTravel.Infrastructure/Payments/SimulatedPaymentGateway.cs
- [x] T006 [US1] Implement `StartPaymentCommand` and `GetPaymentQuery` enforcing `<15m` cutoff, owner check, card/Yape method, and stored amount in src/DMGoTravel.Application/Features/Payments/StartPayment/StartPaymentCommand.cs and src/DMGoTravel.Application/Features/Payments/GetPayment/GetPaymentQuery.cs
- [x] T007 [US1] Expose `POST /api/v1/reservations/{id:guid}/payments` and `GET /api/v1/payments/{id:guid}` in src/DMGoTravel.Api/Endpoints/PaymentEndpoints.cs
- [x] T008 [P] [US1] Implement Culqi Checkout client and countdown UI («Plazo de pago vencido») in frontend-peru-premium/src/integrations/culqiCheckout.ts and frontend-peru-premium/src/pages/CheckoutCulqiPage.tsx
- [x] T009 [P] [US1] Verify card and Yape payment methods in tests/DMGoTravel.Api.IntegrationTests/ReservationPaymentMethodsTests.cs

---

## Phase 3: User Story 2 - Webhooks idempotentes, rechazos y verificación (Priority: P1)

**Goal**: Reconcile Culqi webhooks with HMAC verification, strict deduplication, rejection handling (15m vs 20m tolerance), and «pago en verificación» locking.

**Independent Test**: Run `ReservationPaymentRejectionTests`, `ReservationPaymentPrecedenceTests`, and `Phase6IntegrationsTests`.

- [x] T010 [P] [US2] Implement `HmacWebhookSignatureVerifier` and production secret startup guard in src/DMGoTravel.Infrastructure/Integrations/HmacWebhookSignatureVerifier.cs and src/DMGoTravel.Api/Program.cs
- [x] T011 [US2] Implement `ProcessCulqiWebhookCommand` with `ProcessedWebhookEvent` deduplication, `<20m` validation cutoff, rejection-in-tolerance cancellation, and outbox/audit hooks in src/DMGoTravel.Application/Features/Webhooks/ProcessCulqiWebhookCommand.cs
- [x] T012 [US2] Expose `POST /api/v1/webhooks/culqi` in src/DMGoTravel.Api/Endpoints/WebhookEndpoints.cs
- [x] T013 [P] [US2] Verify rejection messages, tolerance cancellation, precedence, and webhook idempotency in tests/DMGoTravel.Api.IntegrationTests/ReservationPaymentRejectionTests.cs and tests/DMGoTravel.Api.IntegrationTests/ReservationPaymentPrecedenceTests.cs

---

## Phase 4: User Story 3 - Pagos tardíos, duplicados, observados y devoluciones (Priority: P2)

**Goal**: Automatically create `RefundCase` records for late/duplicate/observed charges and support admin-authorized Culqi refund execution and retries.

**Independent Test**: Run `Phase6DomainTests` and `Phase6IntegrationsTests.Refunds_AndCulqiWebhook_ShouldWorkEndToEnd`.

- [x] T014 [P] [US3] Implement `CulqiHttpRefundGateway` in src/DMGoTravel.Infrastructure/Integrations/CulqiHttpRefundGateway.cs
- [x] T015 [US3] Implement `RefundHandlers` (list, detail, authorize, retry) and `RefundDtos` in src/DMGoTravel.Application/Features/Payments/Refunds/RefundHandlers.cs
- [x] T016 [US3] Expose `/api/v1/admin/refund-cases` endpoints in src/DMGoTravel.Api/Endpoints/AdminRefundEndpoints.cs
- [x] T017 [P] [US3] Build admin refund management panel in frontend-peru-premium/src/pages/admin/AdminReportsAndOperations.tsx
- [x] T018 [P] [US3] Verify refund domain rules and end-to-end refund authorization/retry in tests/DMGoTravel.Domain.Tests/Phase6DomainTests.cs and tests/DMGoTravel.Api.IntegrationTests/Phase6IntegrationsTests.cs

---

## Phase 5: Polish & Cross-Cutting Concerns

- [x] T019 [P] Verify payment audit redaction and fail-safe post-payment recovery in tests/DMGoTravel.Api.IntegrationTests/ReservationPaymentAuditTests.cs

---

## Dependencies & Execution Order

- **Phase 1 (Foundational)** → **US1 (P1)** → **US2 (P1)** → **US3 (P2)** → **Phase 5 (Polish)**.
- All 19 tasks are verified implemented in the current codebase (`19/19` complete).
