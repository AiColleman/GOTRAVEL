# Implementation Plan: Gestión, Validación y Publicación de Multimedia

**Branch**: `012-multimedia` | **Date**: 2026-12-06 | **Spec**: [spec.md](spec.md)

**Input**: Feature specification from `/specs/012-multimedia/spec.md`

## Summary

Implements shared image validation (`ImageSignatureValidator.cs` checking JPG/PNG/WebP magic bytes and inclusive 5 MB limit), consumer-aware upload/replace/delete handlers (`MediaHandlers.cs`), draft vs published read endpoints (`MediaEndpoints.cs` with `Cross-Origin-Resource-Policy: cross-origin` for public media), `IMediaStorage` port (`LocalSandboxMediaStorage` in local/sandbox with Amazon S3 `S3MediaStorage` target binding per `ADR-020`), and cache invalidation + auditing across Tours/Packages, Hotels, Room Types, and Mobility.

## Technical Context

**Language/Version**: C# / .NET 10 (`net10.0`) backend; TypeScript 5.8 / React 19 (`frontend-peru-premium/`)

**Primary Dependencies**: ASP.NET Core Minimal API (`FormOptions` 10 MB multipart buffer for clean `413` application handling), MediatR 14.3, EF Core 10 + Npgsql, `ImageSignatureValidator`, `IMediaStorage` (`LocalSandboxMediaStorage`)

**Storage**: PostgreSQL 16 (`media_assets`, `audit_logs`, Amazon RDS in AWS) + object storage behind `IMediaStorage` (`LocalSandboxMediaStorage` locally; private Amazon S3 via `S3MediaStorage` + IAM in AWS, `ADR-020`)

**Testing**: xUnit v3 (`Phase6DomainTests`, `Phase6IntegrationsTests`, `AdminCatalogAndMobilityTests`)

**Target Platform**: Linux Docker container (Amazon EC2 + ALB, `sa-east-1`) + private Amazon S3 (IAM) + React SPA (Amazon S3 + CloudFront, `ADR-020`)

**Project Type**: Web application (Modular Monolith Media Subsystem)

**Performance Goals**: In-memory signature validation (`MemoryBufferThreshold = 10 MB`) with zero temp-disk I/O before rejection

**Constraints**: Magic-byte validation (`JPG`/`PNG`/`WebP`), inclusive 5 MB max, atomic main-image swap on active offers/hotels (`DEC-195`), unpublished draft isolation (`DEC-194`), `admin` RBAC, fail-closed auditing

**Scale/Scope**: Covers `RF24` across 12 HTTP endpoints in `MediaEndpoints.cs` (1 public read, 1 admin preview, 10 consumer image mutations), 1 domain entity (`MediaAsset`), and admin UI upload controls

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*

- **I. Modular Monolith & Clean Architecture**: PASS — `IMediaStorage` decouples binary storage from `DMGoTravel.Domain`/`Application`.
- **II. Backend Financial Authority & Historical Integrity**: PASS — Media changes never alter historical bookings.
- **III. Transactional Concurrency & Zero Overselling**: PASS — `If-Match` / `RowVersion` guards prevent lost image updates and protect active required images.
- **IV. Payment-Verified Lifecycle & Idempotency**: PASS — Upload/replace operations support `Idempotency-Key`.
- **V. Security, Resource Isolation & Append-Only Audit**: PASS — Magic-byte validation (`RS10`), draft preview restricted to `admin`, public media isolated from private reports/exports, fail-closed `AuditLog`.
- **VI. Decoupled Reliability & Outbox Delivery**: PASS — Media storage errors isolate cleanly from reservation/payment flows (`AC02`).
- **VII. Testability & Spec-Driven Traceability**: PASS — Verified without live AWS S3 credentials via `LocalSandboxMediaStorage` in `Phase6DomainTests` and `Phase6IntegrationsTests`.

## Project Structure

### Documentation (this feature)

```text
specs/012-multimedia/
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
├── DMGoTravel.Domain/Modules/Catalog/MediaAsset.cs
├── DMGoTravel.Application/
│   ├── Common/Interfaces/IMediaRepository.cs
│   └── Features/Media/
│       ├── ImageSignatureValidator.cs
│       └── MediaHandlers.cs
├── DMGoTravel.Infrastructure/
│   ├── Integrations/LocalSandboxMediaStorage.cs
│   └── Persistence/Repositories/MediaRepository.cs
└── DMGoTravel.Api/
    ├── Endpoints/MediaEndpoints.cs
    └── Program.cs (FormOptions & CORP header for /api/v1/media)

frontend-peru-premium/src/pages/admin/AdminCommercialAndGovernance.tsx

tests/
├── DMGoTravel.Domain.Tests/Phase6DomainTests.cs
└── DMGoTravel.Api.IntegrationTests/Phase6IntegrationsTests.cs
```

**Structure Decision**: Keeping `MediaAsset` metadata in PostgreSQL and abstracting binary reads/writes behind `IMediaStorage` lets the same validated pipeline run locally with `LocalSandboxMediaStorage` and plug into private Amazon S3 (`S3MediaStorage`, `specs/015-aws-deployment`) in production.

## Complexity Tracking

| Violation | Why Needed | Simpler Alternative Rejected Because |
|---|---|---|
| `LocalSandboxMediaStorage` active in local/test environments (`RC16` / `ADR-020` targets private Amazon S3 via `S3MediaStorage` in production) | Enables full zero-credential local development and CI integration testing (`AC11`) behind `IMediaStorage` while AWS S3 provisioning is tracked in `specs/015-aws-deployment` | Calling live Amazon S3 during local/CI tests requires real cloud credentials and breaks offline test reproducibility |
