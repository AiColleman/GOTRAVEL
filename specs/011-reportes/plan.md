# Implementation Plan: Indicadores Operativos y Reportes Administrativos en PDF

**Branch**: `011-reportes` | **Date**: 2026-12-06 | **Spec**: [spec.md](spec.md)

**Input**: Feature specification from `/specs/011-reportes/spec.md`

## Summary

Implements durable snapshot-based administrative reporting (`ReportSnapshot`), backend calculation of operational/contracted indicators and currency-separated financial movements (`AdminReportHandlers.cs`), dependency-free PII-free PDF 1.4 generation (`ReportPdfBuilder.cs`), and admin report/PDF download endpoints (`AdminReportEndpoints.cs`) integrated with `frontend-peru-premium/src/pages/admin/AdminReportsAndOperations.tsx`.

## Technical Context

**Language/Version**: C# / .NET 10 (`net10.0`) backend; TypeScript 5.8 / React 19 (`frontend-peru-premium/`)

**Primary Dependencies**: ASP.NET Core Minimal API, MediatR 14.3, FluentValidation 12.2, EF Core 10 + Npgsql, native zero-dependency `ReportPdfBuilder` (PDF 1.4)

**Storage**: PostgreSQL 16 (`report_snapshots`, read-only queries against `reservations`, `external_payments`, `refund_cases`, `audit_logs`)

**Testing**: xUnit v3 (`ReportsAndPendingAuditDomainTests`, `AdminReportsAndAuditRecoveryTests`), Playwright (`admin-full-console.spec.ts`)

**Target Platform**: Linux Docker container (Amazon EC2 + ALB, `us-east-2`) + React SPA (Amazon S3 + CloudFront, `ADR-020`)

**Project Type**: Web application (Modular Monolith REST API + Admin UI)

**Performance Goals**: Single-query snapshot capture with `X-Report-Reference-At` header and cached PDF byte persistence per snapshot

**Constraints**: Zero third-party restrictive PDF licenses (pure PDF 1.4 builder), zero client PII in PDF/rows, `admin` RBAC re-verified on download, `Idempotency-Key` on creation

**Scale/Scope**: Covers `HU-19`, `RF16` across 5 endpoints in `AdminReportEndpoints.cs`, 1 domain aggregate (`ReportSnapshot`), pure PDF 1.4 generator, and admin UI

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*

- **I. Modular Monolith & Clean Architecture**: PASS — Pure `ReportPdfBuilder` and `AdminReportHandlers` live cleanly in Application with zero external license/SDK coupling.
- **II. Backend Financial Authority & Historical Integrity**: PASS — Reads immutable reservation snapshots and confirmed `ExternalPayment`/`RefundCase` rows only.
- **III. Transactional Concurrency & Zero Overselling**: PASS — Read-only reporting queries never mutate operational tables.
- **IV. Payment-Verified Lifecycle & Idempotency**: PASS — Report creation supports `Idempotency-Key`; deduplicates financial movements by external transaction ID.
- **V. Security, Resource Isolation & Append-Only Audit**: PASS — Strict `admin` RBAC; PDF excludes all customer PII and card data; creation/export audited.
- **VI. Decoupled Reliability & Outbox Delivery**: PASS — Periods evaluated in Peru time over UTC stored rows.
- **VII. Testability & Spec-Driven Traceability**: PASS — Verified in `ReportsAndPendingAuditDomainTests` and `AdminReportsAndAuditRecoveryTests`.

## Project Structure

### Documentation (this feature)

```text
specs/011-reportes/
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
├── DMGoTravel.Domain/Modules/Reports/ReportSnapshot.cs
├── DMGoTravel.Application/
│   ├── Common/Interfaces/IReportRepository.cs
│   └── Features/Reports/
│       ├── AdminReportHandlers.cs
│       ├── Dtos/ReportDtos.cs
│       └── ReportPdfBuilder.cs
├── DMGoTravel.Infrastructure/Persistence/
│   ├── Configurations/ReportConfiguration.cs
│   ├── Migrations/20261123214220_AddReportsAndPendingAudit.cs
│   └── Repositories/ReportRepository.cs
└── DMGoTravel.Api/Endpoints/AdminReportEndpoints.cs

frontend-peru-premium/src/pages/admin/AdminReportsAndOperations.tsx

tests/
├── DMGoTravel.Domain.Tests/ReportsAndPendingAuditDomainTests.cs
└── DMGoTravel.Api.IntegrationTests/AdminReportsAndAuditRecoveryTests.cs
```

**Structure Decision**: Durable `ReportSnapshot` storage plus zero-dependency `ReportPdfBuilder` avoids third-party PDF licensing risks (`Q-04`) while ensuring the downloaded PDF matches the exact queried summary and rows.

## Complexity Tracking

No constitution violations.
