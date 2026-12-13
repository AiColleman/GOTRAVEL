# Implementation Plan: Consulta de Clientes, Auditoría y Exportación CSV

**Branch**: `010-clientes-auditoria` | **Date**: 2026-12-06 | **Spec**: [spec.md](spec.md)

**Input**: Feature specification from `/specs/010-clientes-auditoria/spec.md`

## Summary

Implements `admin`-only read-only client supervision (`AdminClientEndpoints.cs`), append-only sanitized auditing (`IAuditWriter`, `AuditProjection`, `AuditEndpoints.cs`), post-payment audit recovery (`PendingAuditEntry` + `PendingAuditRecoveryWorker`), and snapshot-consistent formula-safe CSV export jobs (`AdminExportEndpoints.cs` + `ExportCleanupService`) across ASP.NET Core 10, PostgreSQL 16, and `frontend-peru-premium/src/pages/admin/AdminCommercialAndGovernance.tsx`.

## Technical Context

**Language/Version**: C# / .NET 10 (`net10.0`) backend; TypeScript 5.8 / React 19 (`frontend-peru-premium/`)

**Primary Dependencies**: ASP.NET Core Minimal API, `BackgroundService`, MediatR 14.3, FluentValidation 12.2, EF Core 10 + Npgsql

**Storage**: PostgreSQL 16 (`audit_logs`, `pending_audit_entries`, `export_jobs`, `users`, `reservations`)

**Testing**: xUnit v3 (`ReportsAndPendingAuditDomainTests`, `AdminClientTests`, `AdminAuditTests`, `AuditSliceTests`, `AdminClientExportTests`, `AdminAuditExportTests`, `AdminReportsAndAuditRecoveryTests`, `ReservationPaymentAuditTests`), Playwright

**Target Platform**: Linux Docker container (Amazon EC2 + ALB, `sa-east-1`) + React SPA (Amazon S3 + CloudFront, `ADR-020`)

**Project Type**: Web application (Modular Monolith REST API + Background Workers + Admin UI)

**Performance Goals**: Indexed audit/client filtering; durable snapshot CSV generation with `X-Export-Reference-At` header and automated expiration cleanup

**Constraints**: Append-only `IAuditWriter` (ISP segregated from read `IAuditRepository`), zero secrets/PII in `AuditProjection`, formula-injection escaping (`CsvFieldFormatter`), live `admin` re-check & closure redaction on CSV download

**Scale/Scope**: Covers `HU-18`, `RF15`, `RF23` across 8 HTTP endpoints (2 client + 2 audit + 4 export), 3 domain entities, 2 background workers, and admin UI

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*

- **I. Modular Monolith & Clean Architecture**: PASS — `IAuditWriter` segregated from `IAuditRepository` (ISP); `AuditLog` has zero external dependencies.
- **II. Backend Financial Authority & Historical Integrity**: PASS — Read-only supervision never mutates historical records.
- **III. Transactional Concurrency & Zero Overselling**: PASS — Fail-closed audit participates in `IUnitOfWork`.
- **IV. Payment-Verified Lifecycle & Idempotency**: PASS — Export creation supports `Idempotency-Key`; duplicate events never re-audit applied successes.
- **V. Security, Resource Isolation & Append-Only Audit**: PASS — Strict `admin` RBAC, `AuditProjection` redacts secrets, `ClientProjection` anonymizes closed accounts, `CsvFieldFormatter` neutralizes formulas.
- **VI. Decoupled Reliability & Outbox Delivery**: PASS — `PendingAuditRecoveryWorker` recovers post-payment audit writes asynchronously.
- **VII. Testability & Spec-Driven Traceability**: PASS — Covered by 8 dedicated integration/domain test suites.

## Project Structure

### Documentation (this feature)

```text
specs/010-clientes-auditoria/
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
├── DMGoTravel.Domain/Modules/
│   ├── Audit/
│   │   ├── AuditLog.cs
│   │   └── PendingAuditEntry.cs
│   └── Exports/ExportJob.cs
├── DMGoTravel.Application/
│   ├── Common/Interfaces/
│   │   ├── IAdminClientRepository.cs
│   │   ├── IAuditRepository.cs
│   │   ├── IAuditWriter.cs
│   │   ├── IExportRepository.cs
│   │   └── IPendingAuditRepository.cs
│   └── Features/
│       ├── Audit/
│       │   ├── AuditProjection.cs
│       │   ├── Dtos/AuditDtos.cs
│       │   ├── GetAudit/GetAuditQuery.cs
│       │   ├── ListAudit/ListAuditQuery.cs
│       │   └── RecoverPendingAudit/RecoverPendingAuditCommand.cs
│       ├── Clients/
│       │   ├── ClientProjection.cs
│       │   ├── Dtos/ClientDtos.cs
│       │   ├── GetClient/GetClientQuery.cs
│       │   └── ListClients/ListClientsQuery.cs
│       └── Exports/
│           ├── AuditCsvWriter.cs
│           ├── ClientCsvWriter.cs
│           ├── CsvFieldFormatter.cs
│           ├── CreateAuditExport/CreateAuditExportCommand.cs
│           ├── CreateClientsExport/CreateClientsExportCommand.cs
│           ├── DownloadExport/DownloadExportQuery.cs
│           ├── Dtos/ExportDtos.cs
│           └── GetExport/GetExportQuery.cs
├── DMGoTravel.Infrastructure/
│   ├── Persistence/
│   │   ├── AuditWriter.cs
│   │   ├── Configurations/
│   │   │   ├── AuditConfiguration.cs
│   │   │   ├── ExportConfiguration.cs
│   │   │   └── PendingAuditConfiguration.cs
│   │   ├── Exports/ExportCleanupService.cs
│   │   └── Repositories/
│   │       ├── AdminClientRepository.cs
│   │       ├── AuditRepository.cs
│   │       ├── ExportRepository.cs
│   │       └── PendingAuditRepository.cs
│   └── Services/PendingAuditRecoveryWorker.cs
└── DMGoTravel.Api/Endpoints/
    ├── AdminClientEndpoints.cs
    ├── AdminExportEndpoints.cs
    └── AuditEndpoints.cs

frontend-peru-premium/src/pages/admin/AdminCommercialAndGovernance.tsx

tests/
├── DMGoTravel.Domain.Tests/ReportsAndPendingAuditDomainTests.cs
└── DMGoTravel.Api.IntegrationTests/
    ├── AdminAuditExportTests.cs
    ├── AdminAuditTests.cs
    ├── AdminClientExportTests.cs
    ├── AdminClientTests.cs
    ├── AdminReportsAndAuditRecoveryTests.cs
    ├── AuditSliceTests.cs
    └── ReservationPaymentAuditTests.cs
```

**Structure Decision**: Segregating write-only `IAuditWriter`, read-only `IAuditRepository`, recovery outbox `PendingAuditEntry`, and durable `ExportJob` snapshots guarantees immutability, post-payment resilience, and download-time privacy enforcement.

## Complexity Tracking

No constitution violations.
