# Implementation Plan: Pagos Electrónicos Culqi, Confirmación y Devoluciones

**Branch**: `002-pagos` | **Date**: 2026-12-06 | **Spec**: [spec.md](spec.md)

**Input**: Feature specification from `/specs/002-pagos/spec.md`

## Summary

Implements Culqi electronic payment processing (card and Yape), HMAC-SHA256 webhook verification with idempotent consumption, reservation confirmation invariants, rejection/verification handling across the 15+5 minute windows, automatic opening of `RefundCase` records for late/duplicate/observed payments, and admin-authorized refund execution with retry support across backend ASP.NET Core 10 and frontend `CheckoutCulqiPage.tsx` + `AdminReportsAndOperations.tsx`.

## Technical Context

**Language/Version**: C# / .NET 10 (`net10.0`) backend; TypeScript 5.8 / React 19 (`frontend-peru-premium/`)

**Primary Dependencies**: ASP.NET Core Minimal API, MediatR 14.3, FluentValidation 12.2, EF Core 10 + Npgsql, `IHttpClientFactory` (`Culqi` client), `HmacWebhookSignatureVerifier`, Culqi Checkout v4 integration (`culqiCheckout.ts`)

**Storage**: PostgreSQL 16 (`payment_attempts`, `external_payments`, `processed_webhook_events`, `refund_cases`, `idempotency_records`, `audit_logs`, `pending_audit_entries`)

**Testing**: xUnit v3 (`Phase6DomainTests`, `Phase6IntegrationsTests`, `ReservationPaymentMethodsTests`, `ReservationPaymentPrecedenceTests`, `ReservationPaymentRejectionTests`, `ReservationPaymentAuditTests`), Vitest, Playwright (`booking-and-checkout-flow.spec.ts`)

**Target Platform**: Linux Docker container (Amazon EC2 + ALB, `us-east-2`) + React SPA (Amazon S3 + CloudFront, `ADR-020`)

**Project Type**: Web application (Modular Monolith REST API + React SPA)

**Performance Goals**: `Culqi` HTTP client timeout 20s; idempotent webhook processing under concurrent retries with 0 duplicate confirmations

**Constraints**: No PAN/CVV storage (`RN-18`), mandatory `Culqi:WebhookSecret` outside Development (`Program.cs`), exclusive 15/20m cutoffs, post-payment audit fallback via `PendingAuditEntry`, fail-safe email outbox (`004-notificaciones`)

**Scale/Scope**: Covers `HU-08`, `RF07`, `RF08` across 7 endpoints (2 client payment, 1 Culqi webhook, 4 admin refund), 6 domain types, and 2 frontend views

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*

- **I. Modular Monolith & Clean Architecture**: PASS — `IPaymentGateway`, `IRefundGateway`, `IWebhookSignatureVerifier` isolate Culqi HTTP details inside `DMGoTravel.Infrastructure`.
- **II. Backend Financial Authority & Historical Integrity**: PASS — `StartPaymentCommand` reads `Reservation.Total` exclusively from PostgreSQL.
- **III. Transactional Concurrency & Zero Overselling**: PASS — `Reservation.MarkPaymentStarted` bumps `RowVersion` before gateway invocation; webhook reconciliation commits atomically.
- **IV. Payment-Verified Lifecycle & Idempotency**: PASS — `ProcessedWebhookEvent` unique index + `IdempotencyBehavior`; no manual admin confirmation endpoint exists.
- **V. Security, Resource Isolation & Append-Only Audit**: PASS — Owner check on payment endpoints, `admin` RBAC on refunds, HMAC-SHA256 webhook verification, zero card data persisted or logged.
- **VI. Decoupled Reliability & Outbox Delivery**: PASS — Post-payment receipt queued via `NotificationDelivery` outbox and audit failure recovered via `PendingAuditEntry`.
- **VII. Testability & Spec-Driven Traceability**: PASS — Fully testable without live Culqi credentials via simulated fallback and comprehensive integration suites.

## Project Structure

### Documentation (this feature)

```text
specs/002-pagos/
├── plan.md
├── research.md
├── data-model.md
├── quickstart.md
├── contracts/
│   └── api-contract.md
├── checklists/
│   └── requirements.md
└── tasks.md
```

### Source Code (repository root)

```text
src/
├── DMGoTravel.Domain/Modules/Payments/
│   ├── ExternalPayment.cs
│   ├── PaymentAttempt.cs
│   ├── PaymentMethod.cs
│   ├── PaymentStatus.cs
│   ├── ProcessedWebhookEvent.cs
│   └── RefundCase.cs
├── DMGoTravel.Application/
│   ├── Common/Interfaces/
│   │   ├── IPaymentGateway.cs
│   │   ├── IPaymentRepository.cs
│   │   ├── IRefundGateway.cs
│   │   └── IRefundRepository.cs
│   └── Features/
│       ├── Payments/
│       │   ├── Dtos/PaymentDtos.cs
│       │   ├── GetPayment/GetPaymentQuery.cs
│       │   ├── PaymentMapper.cs
│       │   ├── Refunds/RefundDtos.cs
│       │   ├── Refunds/RefundHandlers.cs
│       │   └── StartPayment/StartPaymentCommand.cs
│       └── Webhooks/ProcessCulqiWebhookCommand.cs
├── DMGoTravel.Infrastructure/
│   ├── Integrations/
│   │   ├── CulqiHttpRefundGateway.cs
│   │   ├── ExternalProviderOptions.cs
│   │   └── HmacWebhookSignatureVerifier.cs
│   ├── Payments/
│   │   ├── CulqiHttpPaymentGateway.cs
│   │   └── SimulatedPaymentGateway.cs
│   └── Persistence/
│       ├── Configurations/PaymentsConfiguration.cs
│       └── Repositories/
│           ├── PaymentRepository.cs
│           └── RefundRepository.cs
└── DMGoTravel.Api/Endpoints/
    ├── AdminRefundEndpoints.cs
    ├── PaymentEndpoints.cs
    └── WebhookEndpoints.cs

frontend-peru-premium/src/
├── integrations/culqiCheckout.ts
├── pages/CheckoutCulqiPage.tsx
└── pages/admin/AdminReportsAndOperations.tsx

tests/
├── DMGoTravel.Domain.Tests/Phase6DomainTests.cs
└── DMGoTravel.Api.IntegrationTests/
    ├── Phase6IntegrationsTests.cs
    ├── ReservationPaymentAuditTests.cs
    ├── ReservationPaymentMethodsTests.cs
    ├── ReservationPaymentPrecedenceTests.cs
    └── ReservationPaymentRejectionTests.cs
```

**Structure Decision**: External payment gateway and refund adapters live behind Application ports (`IPaymentGateway`, `IRefundGateway`, `IWebhookSignatureVerifier`) so domain and integration tests execute deterministically without live financial charges.

## Complexity Tracking

No constitution violations. Startup guard in `Program.cs` enforces non-sample `Culqi:WebhookSecret` outside Development.
