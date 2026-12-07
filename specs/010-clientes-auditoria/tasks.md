---
description: "Task list for implemented feature 010-clientes-auditoria"
---

# Tasks: Consulta de Clientes, Auditoría Inmutable y Exportación CSV

**Input**: Design documents from `/specs/010-clientes-auditoria/`
**Prerequisites**: plan.md, spec.md, research.md, data-model.md, contracts/api-contract.md

## Phase 1: Setup & Foundational

- [x] T001 Model `AuditLog`, `PendingAuditEntry`, and `ExportJob` in src/DMGoTravel.Domain/Modules/Audit/AuditLog.cs, src/DMGoTravel.Domain/Modules/Audit/PendingAuditEntry.cs, and src/DMGoTravel.Domain/Modules/Exports/ExportJob.cs
- [x] T002 [P] Configure EF Core mappings, migrations, and `AuditWriter` / repositories in src/DMGoTravel.Infrastructure/Persistence/AuditWriter.cs and src/DMGoTravel.Infrastructure/Persistence/Repositories/AuditRepository.cs

---

## Phase 2: User Story 1 - Consulta solo lectura de clientes (Priority: P3)

**Goal**: Expose paginated `admin` client listing and detail with closed-account PII anonymization and reservation counts.

**Independent Test**: Run `AdminClientTests`.

- [x] T003 [US1] Implement `ListClientsQuery`, `GetClientQuery`, `ClientProjection`, and `AdminClientRepository` in src/DMGoTravel.Application/Features/Clients/ListClients/ListClientsQuery.cs and src/DMGoTravel.Infrastructure/Persistence/Repositories/AdminClientRepository.cs
- [x] T004 [US1] Expose `GET /api/v1/admin/clients` and `GET /api/v1/admin/clients/{id:guid}` in src/DMGoTravel.Api/Endpoints/AdminClientEndpoints.cs and verify in tests/DMGoTravel.Api.IntegrationTests/AdminClientTests.cs

---

## Phase 3: User Story 2 - Auditoría inmutable y recuperación post-cobro (Priority: P3)

**Goal**: Provide filtered append-only audit consultation and background recovery of pending post-payment audit entries.

**Independent Test**: Run `AdminAuditTests`, `AuditSliceTests`, and `AdminReportsAndAuditRecoveryTests`.

- [x] T005 [US2] Implement `ListAuditQuery`, `GetAuditQuery`, `AuditProjection`, and `RecoverPendingAuditCommand` in src/DMGoTravel.Application/Features/Audit/ListAudit/ListAuditQuery.cs and src/DMGoTravel.Application/Features/Audit/RecoverPendingAudit/RecoverPendingAuditCommand.cs
- [x] T006 [US2] Implement `PendingAuditRecoveryWorker` (`BackgroundService`) and expose `/api/v1/admin/audit` in src/DMGoTravel.Infrastructure/Services/PendingAuditRecoveryWorker.cs and src/DMGoTravel.Api/Endpoints/AuditEndpoints.cs
- [x] T007 [P] [US2] Verify fail-closed audit, sanitization, and pending recovery in tests/DMGoTravel.Api.IntegrationTests/AdminAuditTests.cs and tests/DMGoTravel.Api.IntegrationTests/AdminReportsAndAuditRecoveryTests.cs

---

## Phase 4: User Story 3 - Exportación CSV segura de clientes y auditoría (Priority: P3)

**Goal**: Generate snapshot-consistent, formula-neutralized CSV exports with download-time permission and privacy checks plus automated expiry cleanup.

**Independent Test**: Run `AdminClientExportTests` and `AdminAuditExportTests`.

- [x] T008 [US3] Implement `CsvFieldFormatter`, `ClientCsvWriter`, `AuditCsvWriter`, and export commands/queries in src/DMGoTravel.Application/Features/Exports/CsvFieldFormatter.cs and src/DMGoTravel.Application/Features/Exports/DownloadExport/DownloadExportQuery.cs
- [x] T009 [US3] Implement `ExportCleanupService` and expose `/api/v1/admin/exports` endpoints in src/DMGoTravel.Infrastructure/Persistence/Exports/ExportCleanupService.cs and src/DMGoTravel.Api/Endpoints/AdminExportEndpoints.cs
- [x] T010 [P] [US3] Build admin clients/audit/CSV export UI and verify tests in frontend-peru-premium/src/pages/admin/AdminCommercialAndGovernance.tsx, tests/DMGoTravel.Api.IntegrationTests/AdminClientExportTests.cs, and tests/DMGoTravel.Api.IntegrationTests/AdminAuditExportTests.cs

---

## Dependencies & Execution Order

- **Phase 1 (Foundational)** → **US1 (P3)**, **US2 (P3)**, **US3 (P3)**.
- All 10 tasks are verified implemented in the current codebase (`10/10` complete).
