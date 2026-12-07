# API Contract: Identidad y Autenticación

**OpenAPI Source**: `sdd/diseno/openapi/dmgo-api-v1.yaml`
**Implementation**: `src/DMGoTravel.Api/Endpoints/AuthEndpoints.cs`

## Endpoints

| Method | Route | Auth / Role | Purpose |
|---|---|---|---|
| `POST` | `/api/v1/auth/register` | Anonymous | Register local `client` account, issue tokens, enqueue verification email |
| `POST` | `/api/v1/auth/login` | Anonymous | Authenticate email/password, issue RS256 JWT + rotating refresh cookie/token |
| `POST` | `/api/v1/auth/refresh` | Refresh cookie/token | Rotate refresh token (revokes family on reuse detection) |
| `POST` | `/api/v1/auth/logout` | Authenticated / Refresh | Revoke current session refresh token only |
| `POST` | `/api/v1/auth/verify-email` | Anonymous | Consume single-use verification token |
| `POST` | `/api/v1/auth/verify-email/resend` | Authenticated / Anonymous | Reissue fresh verification token invalidating prior token (`005-C`) |
| `POST` | `/api/v1/auth/password/forgot` | Anonymous | Generic response; enqueue single-use reset link if active account exists |
| `POST` | `/api/v1/auth/password/reset` | Anonymous | Reset password via valid token and revoke all sessions |
| `GET` | `/api/v1/auth/google/start` | Anonymous | Initiate Google OAuth 2.0 / OIDC PKCE (`S256`) flow |
| `GET` | `/api/v1/auth/google/callback` | Anonymous | Validate Google callback, create/login account or require password link |
| `POST` | `/api/v1/auth/google/link` | Bearer JWT (`client`) | Explicitly link verified Google identity to authenticated account |

> **Development-only helpers (`Program.cs`)**: `GET /api/v1/auth/dev/verification-token` and `GET /api/v1/auth/dev/password-reset-token` exist strictly when `Environment.IsDevelopment()`.
