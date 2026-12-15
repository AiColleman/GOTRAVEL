# Implementation Plan: Catálogo Turístico Público y Administrativo (Tours y Paquetes)

**Branch**: `006-catalogo` | **Date**: 2026-12-06 | **Spec**: [spec.md](spec.md)

**Input**: Feature specification from `/specs/006-catalogo/spec.md`

## Summary

Implements public browsing/filtering and full administrative lifecycle for Tours and Packages: anonymous catalog listing and detail endpoints accelerated by a Decorator-pattern `IMemoryCache` (`CachedOfferRepository` with `ICacheInvalidator`), admin CRUD/activation/pricing/itinerary/departure endpoints with optimistic concurrency (`If-Match` / `ETag`) and `Idempotency-Key`, strict reservation-protection invariants, and React SPA landing/catalog/detail/admin pages.

## Technical Context

**Language/Version**: C# / .NET 10 (`net10.0`) backend; TypeScript 5.8 / React 19 (`frontend-peru-premium/`)

**Primary Dependencies**: ASP.NET Core Minimal API, MediatR 14.3, FluentValidation 12.2, EF Core 10 + Npgsql, `IMemoryCache` Decorator (`CatalogCachingDecorators.cs`)

**Storage**: PostgreSQL 16 (`offers`, `offer_itinerary_days`, `tour_departures`, `media_assets`, `audit_logs`) + in-process `IMemoryCache` (30s TTL for descriptive public reads only)

**Testing**: xUnit v3 (`CatalogMobilityDomainTests`, `AdminCatalogAndMobilityTests`, `Sprint2QualityAttributeTests`), Vitest, Playwright, k6 (`baseline-ac01.js`, `load-2000vu.js`)

**Target Platform**: Linux Docker container (Amazon EC2 + ALB, `us-east-2`) + React SPA (Amazon S3 + CloudFront, `ADR-020`)

**Project Type**: Web application (Modular Monolith REST API + React SPA)

**Performance Goals**: `p95 ≤ 300 ms` on public catalog reads (verified `54.34 ms` at 50 VUs, `2,489.9 req/s`; `0.00%` 5xx at 2,000 VUs) (`AC01`)

**Constraints**: Cache MUST NEVER serve critical booking availability (`RP06`); `ETag`/`If-Match` optimistic concurrency on admin edits; `admin` RBAC; fail-closed audit

**Scale/Scope**: Covers `HU-01`, `HU-02`, `HU-14`, `HU-15`, `RF01`, `RF02`, `RF13` across 12 HTTP endpoints (2 public + 10 admin), 5 domain types, and 4 SPA pages

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*

- **I. Modular Monolith & Clean Architecture**: PASS — `CachedOfferRepository` wraps `OfferRepository` transparently in Infrastructure via DIP.
- **II. Backend Financial Authority & Historical Integrity**: PASS — Prices in `PEN` (`Money`), historical reservations unaffected by price/discount updates.
- **III. Transactional Concurrency & Zero Overselling**: PASS — `CachedOfferRepository` caches descriptive public reads only; `CreateReservationCommand` reads/locks `TourDeparture` directly from PostgreSQL; capacity reduction below `CapacityCommitted` rejected (`DEC-025`).
- **IV. Payment-Verified Lifecycle & Idempotency**: PASS — Admin mutations support `Idempotency-Key` and `If-Match` (`ETag`).
- **V. Security, Resource Isolation & Append-Only Audit**: PASS — All `/api/v1/admin/catalog/*` routes require `admin`; changes audited via `IAuditWriter`; logical deletion (`RN-30`).
- **VI. Decoupled Reliability & Outbox Delivery**: PASS — UTC storage with Peru date range filtering.
- **VII. Testability & Spec-Driven Traceability**: PASS — Verified in `CatalogMobilityDomainTests`, `AdminCatalogAndMobilityTests`, `Sprint2QualityAttributeTests`, and k6 load tests.

## Project Structure

### Documentation (this feature)

```text
specs/006-catalogo/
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
├── DMGoTravel.Domain/Modules/Catalog/
│   ├── DurationUnit.cs
│   ├── Offer.cs
│   ├── OfferItineraryDay.cs
│   ├── OfferType.cs
│   └── TourDeparture.cs
├── DMGoTravel.Application/
│   ├── Common/Interfaces/
│   │   ├── ICacheInvalidator.cs
│   │   └── IOfferRepository.cs
│   └── Features/
│       ├── Catalog/
│       │   ├── CatalogMapper.cs
│       │   ├── Dtos/CatalogDtos.cs
│       │   ├── GetCatalogOffer/GetCatalogOfferQuery.cs
│       │   └── ListCatalog/ListCatalogQuery.cs
│       └── AdminCatalog/
│           ├── AdminCatalogHandlers.cs
│           └── Dtos/AdminCatalogDtos.cs
├── DMGoTravel.Infrastructure/Persistence/
│   ├── Caching/CatalogCachingDecorators.cs
│   ├── Configurations/CatalogConfiguration.cs
│   └── Repositories/OfferRepository.cs
└── DMGoTravel.Api/Endpoints/
    ├── AdminCatalogEndpoints.cs
    └── CatalogEndpoints.cs

frontend-peru-premium/src/pages/
├── HomePage.tsx
├── ExperiencesCatalogPage.tsx
├── ExperienceDetailBookingPage.tsx
└── admin/AdminCommercialAndGovernance.tsx

tests/
├── DMGoTravel.Domain.Tests/CatalogMobilityDomainTests.cs
├── DMGoTravel.Api.IntegrationTests/
│   ├── AdminCatalogAndMobilityTests.cs
│   └── Sprint2QualityAttributeTests.cs
└── k6/
    ├── baseline-ac01.js
    └── load-2000vu.js
```

**Structure Decision**: Decorator caching (`CachedOfferRepository`) isolates read-performance optimization cleanly inside Infrastructure without polluting Application/Domain logic or violating `RP06`.

## Complexity Tracking

No constitution violations.
