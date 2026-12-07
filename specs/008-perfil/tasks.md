---
description: "Task list for implemented feature 008-perfil"
---

# Tasks: Gestión de Perfil, Cambio de Correo y Baja Lógica de Cuenta

**Input**: Design documents from `/specs/008-perfil/`
**Prerequisites**: plan.md, spec.md, research.md, data-model.md, contracts/api-contract.md

## Phase 1: Setup & Foundational

- [x] T001 Extend `User` and `UserProfile` domain methods for profile edits, email change tokens, and logical closure in src/DMGoTravel.Domain/Modules/Identity/User.cs and src/DMGoTravel.Domain/Modules/Identity/UserProfile.cs
- [x] T002 Add EF Core migration for email-change columns in src/DMGoTravel.Infrastructure/Persistence/Migrations/20261123204500_AddEmailChangeRequest.cs

---

## Phase 2: User Story 1 - Consultar y actualizar datos básicos (Priority: P3)

**Goal**: Allow active clients to read and update `FullName` and optional `Phone` with audit logging and preserved sessions.

**Independent Test**: Run `ProfileSliceTests`.

- [x] T003 [US1] Implement `GetProfileQuery`, `UpdateProfileCommand`, and `ProfileDtos` in src/DMGoTravel.Application/Features/Profile/GetProfile/GetProfileQuery.cs and src/DMGoTravel.Application/Features/Profile/UpdateProfile/UpdateProfileCommand.cs
- [x] T004 [US1] Expose `GET /api/v1/profile` and `PUT /api/v1/profile` in src/DMGoTravel.Api/Endpoints/ProfileEndpoints.cs

---

## Phase 3: User Story 2 - Cambio de correo verificado y cierre de sesiones (Priority: P3)

**Goal**: Support two-step verified email change replacing prior pending tokens, revoking all sessions, and notifying both addresses.

**Independent Test**: Run `ProfileSliceTests` email-change test cases.

- [x] T005 [US2] Implement `RequestEmailChangeCommand` and `ConfirmEmailChangeCommand` in src/DMGoTravel.Application/Features/Profile/RequestEmailChange/RequestEmailChangeCommand.cs and src/DMGoTravel.Application/Features/Profile/ConfirmEmailChange/ConfirmEmailChangeCommand.cs
- [x] T006 [US2] Expose `POST /api/v1/profile/email-change` and `POST /api/v1/profile/email-change/confirm` in src/DMGoTravel.Api/Endpoints/ProfileEndpoints.cs

---

## Phase 4: User Story 3 - Baja lógica protegiendo operaciones e historial (Priority: P3)

**Goal**: Allow logical closure of non-admin accounts only when zero active reservations, unresolved payments, or open refunds exist, revoking all access and preserving history.

**Independent Test**: Run `UserProfileDomainTests`, `ProfileSliceTests`, and `account-and-security-flow.spec.ts`.

- [x] T007 [US3] Implement `RequestAccountClosureCommand` enforcing blocker checks, logical closure, session/token revocation, and fail-closed audit in src/DMGoTravel.Application/Features/Profile/RequestClosure/RequestAccountClosureCommand.cs
- [x] T008 [US3] Expose `POST /api/v1/profile/closure` in src/DMGoTravel.Api/Endpoints/ProfileEndpoints.cs
- [x] T009 [P] [US3] Build traveler profile, email change, and closure UI in frontend-peru-premium/src/pages/TravelerAccountPage.tsx
- [x] T010 [P] [US3] Verify domain and integration profile/closure rules in tests/DMGoTravel.Domain.Tests/UserProfileDomainTests.cs and tests/DMGoTravel.Api.IntegrationTests/ProfileSliceTests.cs

---

## Dependencies & Execution Order

- **Phase 1 (Foundational)** → **US1 (P3)** → **US2 (P3)** → **US3 (P3)**.
- All 10 tasks are verified implemented in the current codebase (`10/10` complete).
