---
description: "Task list for implemented feature 005-identidad"
---

# Tasks: Identidad, Autenticación JWT RS256, Verificación y Google OAuth

**Input**: Design documents from `/specs/005-identidad/`
**Prerequisites**: plan.md, spec.md, research.md, data-model.md, contracts/api-contract.md

## Phase 1: Setup & Foundational

- [x] T001 Model `User`, `UserProfile`, `UserRole`, `UserStatus`, and `RefreshToken` in src/DMGoTravel.Domain/Modules/Identity/User.cs and src/DMGoTravel.Domain/Modules/Identity/RefreshToken.cs
- [x] T002 [P] Define security ports (`IJwtTokenService`, `IPasswordHasher`, `IGoogleOAuthService`, `IUserRepository`, `IRefreshTokenRepository`, `ICurrentUser`) in src/DMGoTravel.Application/Common/Interfaces/IUserRepository.cs
- [x] T003 [P] Implement `JwtKeyProvider`, `JwtTokenService` (RS256), and `PasswordHasherService` (PBKDF2) in src/DMGoTravel.Infrastructure/Auth/JwtTokenService.cs and src/DMGoTravel.Infrastructure/Auth/PasswordHasherService.cs
- [x] T004 Configure EF Core identity schema, migrations, and PostgreSQL Data Protection XML repository in src/DMGoTravel.Infrastructure/Persistence/Configurations/IdentityConfiguration.cs and src/DMGoTravel.Infrastructure/Persistence/DataProtection/EfCoreDataProtectionXmlRepository.cs
- [x] T005 [P] Implement `UserRepository` and `RefreshTokenRepository` in src/DMGoTravel.Infrastructure/Persistence/Repositories/UserRepository.cs and src/DMGoTravel.Infrastructure/Persistence/Repositories/RefreshTokenRepository.cs

---

## Phase 2: User Story 1 - Registro local, verificación y reemisión `005-C` (Priority: P1) 🎯 MVP

**Goal**: Enable client registration with secure password hashing, single-use email verification, and secure token replacement on resend.

**Independent Test**: Run `SliceEndToEndTests` and `ContractSliceTests`.

- [x] T006 [US1] Implement `RegisterCommand`, `VerifyEmailCommand`, and `ResendVerificationCommand` (`005-C`) in src/DMGoTravel.Application/Features/Auth/Register/RegisterCommand.cs, src/DMGoTravel.Application/Features/Auth/VerifyEmail/VerifyEmailCommand.cs, and src/DMGoTravel.Application/Features/Auth/ResendVerification/ResendVerificationCommand.cs
- [x] T007 [US1] Expose `/register`, `/verify-email`, and `/verify-email/resend` in src/DMGoTravel.Api/Endpoints/AuthEndpoints.cs

---

## Phase 3: User Story 2 - Login, rotación de refresh y logout (Priority: P1)

**Goal**: Issue short-lived RS256 access tokens + rotating refresh token families with reuse detection and single-session logout.

**Independent Test**: Run `SliceEndToEndTests` and `account-and-security-flow.spec.ts`.

- [x] T008 [US2] Implement `LoginCommand`, `RefreshCommand` (rotation + family reuse revocation), and `LogoutCommand` in src/DMGoTravel.Application/Features/Auth/Login/LoginCommand.cs, src/DMGoTravel.Application/Features/Auth/Refresh/RefreshCommand.cs, and src/DMGoTravel.Application/Features/Auth/Logout/LogoutCommand.cs
- [x] T009 [P] [US2] Implement `AuthCookies`, `CurrentUser`, and JWT Bearer `ProblemDetails` challenge/forbidden handlers in src/DMGoTravel.Api/Auth/AuthCookies.cs and src/DMGoTravel.Api/Program.cs
- [x] T010 [US2] Expose `/login`, `/refresh`, and `/logout` in src/DMGoTravel.Api/Endpoints/AuthEndpoints.cs

---

## Phase 4: User Story 3 - Recuperación de contraseña (Priority: P1)

**Goal**: Support generic forgot-password requests and single-use password reset with global session revocation.

**Independent Test**: Run `RecoverySliceTests`.

- [x] T011 [US3] Implement `ForgotPasswordCommand` and `ResetPasswordCommand` in src/DMGoTravel.Application/Features/Auth/ForgotPassword/ForgotPasswordCommand.cs and src/DMGoTravel.Application/Features/Auth/ResetPassword/ResetPasswordCommand.cs
- [x] T012 [US3] Expose `/password/forgot` and `/password/reset` in src/DMGoTravel.Api/Endpoints/AuthEndpoints.cs and verify in tests/DMGoTravel.Api.IntegrationTests/RecoverySliceTests.cs

---

## Phase 5: User Story 4 - Google OAuth 2.0 / OIDC PKCE (Priority: P2)

**Goal**: Support Google OAuth PKCE (`S256`) login for new accounts and explicit authenticated linking for existing password accounts.

**Independent Test**: Verify Google start/callback/link handlers and SPA login button integration.

- [x] T013 [P] [US4] Implement `GoogleOAuthService` and `GoogleOAuthOptions` (PKCE `S256`) in src/DMGoTravel.Infrastructure/Auth/GoogleOAuthService.cs
- [x] T014 [US4] Implement `GoogleCallbackCommand` and `GoogleLinkCommand` in src/DMGoTravel.Application/Features/Auth/Google/GoogleCallbackCommand.cs and src/DMGoTravel.Application/Features/Auth/Google/GoogleLinkCommand.cs
- [x] T015 [US4] Expose `/google/start`, `/google/callback`, and `/google/link` in src/DMGoTravel.Api/Endpoints/AuthEndpoints.cs

---

## Phase 6: User Story 5 - RBAC, Admin Bootstrap y SPA Auth (Priority: P1)

**Goal**: Enforce `client`/`admin` RBAC, controlled admin bootstrap (zero public admin signup), and connect React SPA auth UI.

**Independent Test**: Run `ContractSliceTests.CT02_Security_ShouldMatchDeclaredRequirements` and `account-and-security-flow.spec.ts`.

- [x] T016 [P] [US5] Implement `AdminBootstrapper` and `DevelopmentDataSeeder` for controlled admin provisioning in src/DMGoTravel.Infrastructure/Persistence/AdminBootstrapper.cs
- [x] T017 [P] [US5] Implement SPA `AuthContext` and `AuthEditorialPage` in frontend-peru-premium/src/context/AuthContext.tsx and frontend-peru-premium/src/pages/AuthEditorialPage.tsx
- [x] T018 [P] [US5] Verify RBAC, recovery, and E2E security flows in tests/DMGoTravel.Api.IntegrationTests/ContractSliceTests.cs and frontend-peru-premium/e2e/account-and-security-flow.spec.ts

---

## Dependencies & Execution Order

- **Phase 1 (Foundational)** → **US1 (P1)** → **US2 (P1)** → **US3 (P1)** → **US4 (P2)** & **US5 (P1)**.
- All 18 tasks are verified implemented in the current codebase (`18/18` complete).
