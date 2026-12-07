# Data Model: Perfil y Baja Lógica

Source of truth: `src/DMGoTravel.Domain/Modules/Identity/User.cs`, `UserProfile.cs`, and `src/DMGoTravel.Infrastructure/Persistence/Migrations/20261123204500_AddEmailChangeRequest.cs`.

## Fields Extended on `User` & `UserProfile`

- **`UserProfile`**: `FullName` (required, trimmed), `Phone` (optional, nullable).
- **`User` (Email Change)**: `PendingEmail`, `PendingNormalizedEmail`, `EmailChangeTokenHash`, `EmailChangeRequestedAtUtc`, `EmailChangeExpiresAtUtc`.
- **`User` (Closure & Revocation)**: `Status` (`UserStatus.Active` → `UserStatus.Closed`), `DeletedAtUtc`, `SecurityVersion` (incremented on email change and closure to invalidate active JWTs/refresh families).
