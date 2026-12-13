# Implementation Plan: Identidad, Autenticación JWT RS256, Verificación y Google OAuth

**Branch**: `005-identidad` | **Date**: 2026-12-06 | **Spec**: [spec.md](spec.md)

**Input**: Feature specification from `/specs/005-identidad/spec.md`

## Summary

Implements DMGOTRAVEL's dedicated in-monolith Identity & Authentication subsystem: local registration and login with PBKDF2 (`PasswordHasherService`), stateless RS256 JWT access tokens (5-minute lifetime via `JwtKeyProvider`/`JwtTokenService`), HttpOnly secure cookies + CSRF header with rotating `RefreshToken` families and reuse detection, single-use email verification with secure resend (`005-C`), password recovery with global `SecurityVersion` revocation, Google OAuth 2.0 / OIDC PKCE (`S256`) login & account linking (`GoogleOAuthService`), and controlled admin provisioning (`AdminBootstrapper` / `DevelopmentDataSeeder`).

## Technical Context

**Language/Version**: C# / .NET 10 (`net10.0`) backend; TypeScript 5.8 / React 19 (`frontend-peru-premium/`)

**Primary Dependencies**: ASP.NET Core Minimal API, `Microsoft.AspNetCore.Authentication.JwtBearer` 10.0.1, `Microsoft.IdentityModel.JsonWebTokens` 8.14.0, ASP.NET Core Data Protection (EF Core XML repository outside Development), MediatR 14.3, FluentValidation 12.2, EF Core 10 + Npgsql

**Storage**: PostgreSQL 16 (`users`, `user_profiles`, `refresh_tokens`, `data_protection_keys`, `audit_logs`)

**Testing**: xUnit v3 (`UserProfileDomainTests`, `SliceEndToEndTests`, `RecoverySliceTests`, `ContractSliceTests`), Vitest, Playwright (`account-and-security-flow.spec.ts`), OWASP ZAP script (`tests/quality/run-ac04-owasp-zap.ps1`)

**Target Platform**: Linux Docker container (Amazon EC2 + ALB, `sa-east-1`) + React SPA (Amazon S3 + CloudFront, `ADR-020`)

**Project Type**: Web application (Stateless JWT REST API + React SPA `AuthContext` & `AuthEditorialPage`)

**Performance Goals**: Stateless JWT signature validation in-process without DB hit on standard authorized reads (`AC03`); Google OAuth HTTP timeout 15s

**Constraints**: RS256 asymmetric signing, 5-minute access token TTL, PBKDF2 password hashing, Data Protection keys persisted in PostgreSQL in production (`EfCoreDataProtectionXmlRepository`), zero plaintext secrets/tokens in logs or audit

**Scale/Scope**: Covers `HU-03`, `HU-04`, `HU-05`, `RF03`, `RF04`, `005-C` across 11 endpoints in `AuthEndpoints.cs`, 9 CQRS commands, 5 domain types, and SPA auth context/pages

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*

- **I. Modular Monolith & Clean Architecture**: PASS — Domain `User`/`RefreshToken` have zero ASP.NET Core or JWT library dependencies.
- **II. Backend Financial Authority & Historical Integrity**: PASS — Identity enforces verified email prior to booking/payment.
- **III. Transactional Concurrency & Zero Overselling**: PASS — Unique normalized email index and atomic refresh token rotation in PostgreSQL.
- **IV. Payment-Verified Lifecycle & Idempotency**: PASS — Verification consumption and resend preserve single-use token invariants.
- **V. Security, Resource Isolation & Append-Only Audit**: PASS — RS256 JWT, PBKDF2, rotating refresh tokens with reuse detection, Google PKCE `S256`, RBAC `client`/`admin`, audited identity operations without secrets.
- **VI. Decoupled Reliability & Outbox Delivery**: PASS — Verification and reset emails dispatched asynchronously via `004-notificaciones`.
- **VII. Testability & Spec-Driven Traceability**: PASS — Dev token helpers (`/api/v1/auth/dev/*`) active strictly in Development enable full integration and E2E testing without live email credentials.

## Project Structure

### Documentation (this feature)

```text
specs/005-identidad/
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
│   ├── RefreshToken.cs
│   ├── User.cs
│   ├── UserProfile.cs
│   ├── UserRole.cs
│   └── UserStatus.cs
├── DMGoTravel.Application/
│   ├── Common/Interfaces/
│   │   ├── ICurrentUser.cs
│   │   ├── IGoogleOAuthService.cs
│   │   ├── IJwtTokenService.cs
│   │   ├── IPasswordHasher.cs
│   │   ├── IRefreshTokenRepository.cs
│   │   └── IUserRepository.cs
│   ├── Common/Security/
│   │   ├── AuthTokenPolicy.cs
│   │   ├── IAdminAccessGuard.cs
│   │   └── TokenGenerator.cs
│   └── Features/Auth/
│       ├── AuthMapper.cs
│       ├── Dtos/AuthDtos.cs
│       ├── ForgotPassword/ForgotPasswordCommand.cs
│       ├── Google/GoogleCallbackCommand.cs
│       ├── Google/GoogleLinkCommand.cs
│       ├── Login/LoginCommand.cs
│       ├── Logout/LogoutCommand.cs
│       ├── Refresh/RefreshCommand.cs
│       ├── Register/RegisterCommand.cs
│       ├── ResendVerification/ResendVerificationCommand.cs
│       ├── ResetPassword/ResetPasswordCommand.cs
│       └── VerifyEmail/VerifyEmailCommand.cs
├── DMGoTravel.Infrastructure/
│   ├── Auth/
│   │   ├── GoogleOAuthOptions.cs
│   │   ├── GoogleOAuthService.cs
│   │   ├── JwtKeyProvider.cs
│   │   ├── JwtOptions.cs
│   │   ├── JwtTokenService.cs
│   │   └── PasswordHasherService.cs
│   └── Persistence/
│       ├── AdminBootstrapper.cs
│       ├── Configurations/IdentityConfiguration.cs
│       ├── DataProtection/EfCoreDataProtectionXmlRepository.cs
│       └── Repositories/
│           ├── RefreshTokenRepository.cs
│           └── UserRepository.cs
└── DMGoTravel.Api/
    ├── Auth/
    │   ├── AuthCookies.cs
    │   └── CurrentUser.cs
    └── Endpoints/AuthEndpoints.cs

frontend-peru-premium/src/
├── context/AuthContext.tsx
└── pages/AuthEditorialPage.tsx

tests/
├── DMGoTravel.Domain.Tests/UserProfileDomainTests.cs
└── DMGoTravel.Api.IntegrationTests/
    ├── ContractSliceTests.cs
    ├── RecoverySliceTests.cs
    └── SliceEndToEndTests.cs
```

**Structure Decision**: Self-contained Clean Architecture Identity module using RS256 JWT + PostgreSQL-persisted refresh token families and Data Protection keys, keeping `DMGoTravel.Domain` free of ASP.NET Identity framework coupling.

## Complexity Tracking

| Violation | Why Needed | Simpler Alternative Rejected Because |
|---|---|---|
| Custom in-monolith Identity module (PBKDF2 + RS256 + `RefreshToken` entity) instead of ASP.NET Core Identity `IdentityDbContext` (`RC12` initial doc) | Keeps `DMGoTravel.Domain` with 0 EF/ASP.NET dependencies (Principle I), gives exact control over refresh token family reuse detection (`DEC-142`), `SecurityVersion`, single-use verification resend (`005-C`), and Google PKCE linking (`DEC-146`) | ASP.NET Core Identity couples `User` to `Microsoft.AspNetCore.Identity` and lacks built-in rotating refresh token family revocation |
