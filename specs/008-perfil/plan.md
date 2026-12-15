# Implementation Plan: Gestión de Perfil, Cambio de Correo y Baja Lógica

**Branch**: `008-perfil` | **Date**: 2026-12-06 | **Spec**: [spec.md](spec.md)

**Input**: Feature specification from `/specs/008-perfil/spec.md`

## Summary

Implements self-service profile read/update (`FullName`, `Phone`), verified two-step email change with single-use token replacement and global session revocation (`SecurityVersion`), and logical account closure guarded by active reservation/payment/refund checks across ASP.NET Core 10 (`ProfileEndpoints.cs`), PostgreSQL 16 (`20261123204500_AddEmailChangeRequest.cs`), and `frontend-peru-premium/src/pages/TravelerAccountPage.tsx`.

## Technical Context

**Language/Version**: C# / .NET 10 (`net10.0`) backend; TypeScript 5.8 / React 19 (`frontend-peru-premium/`)

**Primary Dependencies**: ASP.NET Core Minimal API, MediatR 14.3, FluentValidation 12.2, EF Core 10 + Npgsql

**Storage**: PostgreSQL 16 (`users`, `user_profiles`, `refresh_tokens`, `notification_deliveries`, `audit_logs`)

**Testing**: xUnit v3 (`UserProfileDomainTests`, `ProfileSliceTests`), Playwright (`account-and-security-flow.spec.ts`)

**Target Platform**: Linux Docker container (Amazon EC2 + ALB, `us-east-2`) + React SPA (Amazon S3 + CloudFront, `ADR-020`)

**Project Type**: Web application (Modular Monolith REST API + React SPA)

**Performance Goals**: Atomic single-transaction profile updates, email-change confirmation, and account closure

**Constraints**: Strict owner-only access (`ICurrentUser`), `Idempotency-Key` / `If-Match` concurrency protection, fail-closed `IAuditWriter`, zero admin closure via client flow, zero secrets in notices/audit

**Scale/Scope**: Covers `HU-12`, `HU-13`, `RF12` across 5 endpoints in `ProfileEndpoints.cs`, 5 CQRS handlers, and `TravelerAccountPage.tsx`

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*

- **I. Modular Monolith & Clean Architecture**: PASS — Handlers coordinate via `IUserRepository`, `IReservationRepository`, `IRefundRepository`, `IRefreshTokenRepository`, `IUnitOfWork`.
- **II. Backend Financial Authority & Historical Integrity**: PASS — Profile edits and logical closure never mutate historical reservation snapshots.
- **III. Transactional Concurrency & Zero Overselling**: PASS — Email uniqueness re-verified atomically inside transaction on confirmation; closure evaluates live active operations.
- **IV. Payment-Verified Lifecycle & Idempotency**: PASS — Closure never cancels bookings or refunds; idempotent against duplicate calls.
- **V. Security, Resource Isolation & Append-Only Audit**: PASS — Owner-only endpoints, global session revocation via `SecurityVersion` + `RefreshToken` revocation, logical deletion (`RN-30`), fail-closed `AuditLog`.
- **VI. Decoupled Reliability & Outbox Delivery**: PASS — Email-change verification and dual security notices queued asynchronously via `004-notificaciones`.
- **VII. Testability & Spec-Driven Traceability**: PASS — Verified in `UserProfileDomainTests`, `ProfileSliceTests`, and `account-and-security-flow.spec.ts`.

## Project Structure

### Documentation (this feature)

```text
specs/008-perfil/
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
├── DMGoTravel.Domain/Modules/Identity/
│   ├── User.cs
│   ├── UserProfile.cs
│   └── UserStatus.cs
├── DMGoTravel.Application/Features/Profile/
│   ├── ConfirmEmailChange/ConfirmEmailChangeCommand.cs
│   ├── Dtos/ProfileDtos.cs
│   ├── GetProfile/GetProfileQuery.cs
│   ├── RequestClosure/RequestAccountClosureCommand.cs
│   ├── RequestEmailChange/RequestEmailChangeCommand.cs
│   └── UpdateProfile/UpdateProfileCommand.cs
├── DMGoTravel.Infrastructure/Persistence/Migrations/
│   └── 20261123204500_AddEmailChangeRequest.cs
└── DMGoTravel.Api/Endpoints/ProfileEndpoints.cs

frontend-peru-premium/src/pages/TravelerAccountPage.tsx

tests/
├── DMGoTravel.Domain.Tests/UserProfileDomainTests.cs
└── DMGoTravel.Api.IntegrationTests/ProfileSliceTests.cs
```

**Structure Decision**: Profile & closure operations extend the existing `User` / `UserProfile` aggregate cleanly via dedicated `Features/Profile/` CQRS handlers without duplicating identity storage.

## Complexity Tracking

No constitution violations.
