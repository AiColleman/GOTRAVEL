---
description: "Task list for implemented feature 011-reportes"
---

# Tasks: Indicadores Operativos y Reportes Administrativos en PDF

**Input**: Design documents from `/specs/011-reportes/`
**Prerequisites**: plan.md, spec.md, research.md, data-model.md, contracts/api-contract.md

## Phase 1: Setup & Foundational

- [x] T001 Model `ReportSnapshot` domain aggregate in src/DMGoTravel.Domain/Modules/Reports/ReportSnapshot.cs
- [x] T002 [P] Configure EF Core mapping, migration, and `ReportRepository` in src/DMGoTravel.Infrastructure/Persistence/Configurations/ReportConfiguration.cs, src/DMGoTravel.Infrastructure/Persistence/Migrations/20261123214220_AddReportsAndPendingAudit.cs, and src/DMGoTravel.Infrastructure/Persistence/Repositories/ReportRepository.cs

---

## Phase 2: User Story 1 - Indicadores operativos y financieros en backend (Priority: P3)

**Goal**: Compute snapshot-consistent operational and currency-separated financial metrics on the backend with Peru-time period and optional offer/hotel filters.

**Independent Test**: Run `AdminReportsAndAuditRecoveryTests`.

- [x] T003 [US1] Implement `AdminReportHandlers` and `ReportDtos` separating contracted amounts vs confirmed financial movements in src/DMGoTravel.Application/Features/Reports/AdminReportHandlers.cs and src/DMGoTravel.Application/Features/Reports/Dtos/ReportDtos.cs
- [x] T004 [US1] Expose `POST /api/v1/admin/reports`, `GET /api/v1/admin/reports/{id:guid}`, and `GET /api/v1/admin/reports/{id:guid}/rows` in src/DMGoTravel.Api/Endpoints/AdminReportEndpoints.cs

---

## Phase 3: User Story 2 - Exportación oficial a PDF sin PII (Priority: P3)

**Goal**: Generate and serve valid PDF 1.4 reports directly from `ReportSnapshot` excluding all client PII.

**Independent Test**: Run `ReportsAndPendingAuditDomainTests` and `AdminReportsAndAuditRecoveryTests`.

- [x] T005 [US2] Implement zero-dependency PDF 1.4 generator `ReportPdfBuilder` (zero client PII) in src/DMGoTravel.Application/Features/Reports/ReportPdfBuilder.cs
- [x] T006 [US2] Expose `POST /api/v1/admin/reports/{id:guid}/pdf` and `GET /api/v1/admin/reports/{id:guid}/pdf` in src/DMGoTravel.Api/Endpoints/AdminReportEndpoints.cs
- [x] T007 [P] [US2] Build admin reporting & PDF download UI in frontend-peru-premium/src/pages/admin/AdminReportsAndOperations.tsx
- [x] T008 [P] [US2] Verify report math, snapshot immutability, and PII-free PDF generation in tests/DMGoTravel.Domain.Tests/ReportsAndPendingAuditDomainTests.cs and tests/DMGoTravel.Api.IntegrationTests/AdminReportsAndAuditRecoveryTests.cs

---

## Dependencies & Execution Order

- **Phase 1 (Foundational)** → **US1 (P3)** → **US2 (P3)**.
- All 8 tasks are verified implemented in the current codebase (`8/8` complete).
