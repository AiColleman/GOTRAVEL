# Phase 0 Research: Identidad y Autenticación

## Technical Decisions

### 1. RS256 Short-Lived JWT + Rotating Refresh Token Families (`DEC-142`)
- **Decision**: Issue 5-minute RS256 access tokens (`JwtTokenService` + `JwtKeyProvider`) paired with hashed PostgreSQL `RefreshToken` records carrying `FamilyId` and `SecurityVersion`, delivered via secure cookies (`AuthCookies.cs`) + CSRF protection.
- **Rationale**: Stateless API authentication (`AC03`) combined with immediate family revocation upon reuse detection and instant global invalidation via `SecurityVersion` on password reset or account closure.
- **Alternatives considered**: Long-lived HS256 JWTs without rotation (cannot detect token theft); server-side session cookies (violates `RC12` / `AC03`).

### 2. Google OAuth 2.0 / OIDC with PKCE (`S256`) & Anti-Takeover Linking (`DEC-146`)
- **Decision**: Implement `GET /api/v1/auth/google/start`, `GET /api/v1/auth/google/callback`, and `POST /api/v1/auth/google/link` using PKCE (`S256`) and strict verified-email checks; block automatic takeover when a local password account already owns the email.
- **Rationale**: Prevents account takeover while seamlessly creating `client` accounts for new Google users and supporting explicit authenticated linking.
- **Alternatives considered**: Auto-merging Google accounts into existing unlinked local accounts (security risk rejected by `DEC-146`).

### 3. Production Data Protection Persistence in PostgreSQL
- **Decision**: Persist ASP.NET Core Data Protection XML keys into PostgreSQL (`EfCoreDataProtectionXmlRepository`, migration `20261204201931_AddDataProtectionKeys`) outside Development.
- **Rationale**: Docker containers on EC2 (stateless per `ADR-020`) are replaced on every deploy; DB-backed keys in Amazon RDS preserve OAuth state and cookie protection across container replacements.
- **Alternatives considered**: Ephemeral container disk (breaks cookies/OAuth state on every deploy).
