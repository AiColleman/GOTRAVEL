# Implementation Plan: Movilidad Informativa en Landing y Administración

**Branch**: `013-movilidad-informativa` | **Date**: 2026-12-06 | **Spec**: [spec.md](spec.md)

**Input**: Feature specification from `/specs/013-movilidad-informativa/spec.md`

## Summary

Implements the informational-only Mobility showcase (`MobilityItem` aggregate, `ListPublicMobilityQuery` cached via `CachedMobilityRepository` Decorator, `AdminMobilityHandlers` enforcing inactive-on-create, active uniqueness, positive capacity, single image requirement, `If-Match`/`Idempotency-Key`, and fail-closed auditing) exposed through `MobilityEndpoints.cs` and rendered in `frontend-peru-premium/src/pages/HomePage.tsx`, `HotelsAndMobilityPages.tsx`, and `AdminCommercialAndGovernance.tsx`.

## Technical Context

**Language/Version**: C# / .NET 10 (`net10.0`) backend; TypeScript 5.8 / React 19 (`frontend-peru-premium/`)

**Primary Dependencies**: ASP.NET Core Minimal API, MediatR 14.3, FluentValidation 12.2, EF Core 10 + Npgsql, `IMemoryCache` Decorator (`CachedMobilityRepository`)

**Storage**: PostgreSQL 16 (`mobility_items`, `media_assets`, `audit_logs`) + `IMemoryCache` (30s TTL for public reads, invalidated on admin writes)

**Testing**: xUnit v3 (`CatalogMobilityDomainTests`, `AdminCatalogAndMobilityTests`), Vitest, Playwright, k6 (`load-2000vu.js`)

**Target Platform**: Linux Docker container (Amazon EC2 + ALB, `us-east-2`) + React SPA (Amazon S3 + CloudFront, `ADR-020`)

**Project Type**: Web application (Modular Monolith REST API + React SPA)

**Performance Goals**: `0.00%` HTTP 5xx under 2,000 VU concurrent ramp (`load-2000vu.js`) (`AC01`, `AC03`)

**Constraints**: Strictly informational (no booking/pricing/availability coupling), single main image (`012-multimedia`), `admin` RBAC, `If-Match`/`ETag` concurrency, fail-closed audit

**Scale/Scope**: Covers `DEC-038`–`DEC-052` across 7 HTTP endpoints in `MobilityEndpoints.cs` (1 public + 6 admin) + 1 image endpoint in `MediaEndpoints.cs`, 1 domain entity (`MobilityItem`), and SPA landing/admin views

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*

- **I. Modular Monolith & Clean Architecture**: PASS — `MobilityItem` isolated in `DMGoTravel.Domain/Modules/Mobility` with zero external dependencies.
- **II. Backend Financial Authority & Historical Integrity**: PASS — Strictly informational; does not touch prices or bookings.
- **III. Transactional Concurrency & Zero Overselling**: PASS — `CachedMobilityRepository` caches strictly descriptive public reads and invalidates on admin writes; `If-Match` prevents lost admin updates.
- **IV. Payment-Verified Lifecycle & Idempotency**: PASS — Admin creation supports `Idempotency-Key`.
- **V. Security, Resource Isolation & Append-Only Audit**: PASS — Admin mutations require `admin`, validate single image via `012-multimedia`, and write fail-closed `AuditLog`.
- **VI. Decoupled Reliability & Outbox Delivery**: PASS — Independent of reservation/payment pipelines.
- **VII. Testability & Spec-Driven Traceability**: PASS — Verified in `CatalogMobilityDomainTests`, `AdminCatalogAndMobilityTests`, and `load-2000vu.js`.

## Project Structure

### Documentation (this feature)

```text
specs/013-movilidad-informativa/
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
├── DMGoTravel.Domain/Modules/Mobility/MobilityItem.cs
├── DMGoTravel.Application/
│   ├── Common/Interfaces/IMobilityRepository.cs
│   └── Features/Mobility/
│       ├── Admin/AdminMobilityHandlers.cs
│       ├── Dtos/MobilityDtos.cs
│       └── ListPublicMobility/ListPublicMobilityQuery.cs
├── DMGoTravel.Infrastructure/Persistence/
│   ├── Caching/CatalogCachingDecorators.cs
│   ├── Configurations/MobilityConfiguration.cs
│   ├── Migrations/20261123212113_AddMobilityCategory.cs
│   └── Repositories/MobilityRepository.cs
└── DMGoTravel.Api/Endpoints/MobilityEndpoints.cs

frontend-peru-premium/src/pages/
├── HomePage.tsx
├── HotelsAndMobilityPages.tsx
└── admin/AdminCommercialAndGovernance.tsx

tests/
├── DMGoTravel.Domain.Tests/CatalogMobilityDomainTests.cs
├── DMGoTravel.Api.IntegrationTests/AdminCatalogAndMobilityTests.cs
└── k6/load-2000vu.js
```

**Structure Decision**: Dedicated `Mobility` module inside the Modular Monolith keeps informational vehicle categories completely decoupled from `Reservations`, `Payments`, and `Catalog` pricing while reusing `IMemoryCache` Decorator and `012-multimedia` image validation.

## Complexity Tracking

No constitution violations.
