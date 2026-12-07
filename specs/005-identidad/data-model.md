# Data Model: Identidad y Autenticación

Source of truth: `src/DMGoTravel.Domain/Modules/Identity/` and `src/DMGoTravel.Infrastructure/Persistence/Configurations/IdentityConfiguration.cs`.

## Entities

### `User` (`User.cs`)
| Field | Type | Constraints / Notes |
|---|---|---|
| `Id` / `PublicId` | `long` / `Guid` | Internal PK + external UUID |
| `Email` / `NormalizedEmail` | `string` | Unique index on `NormalizedEmail` |
| `PasswordHash` | `string` | PBKDF2 salted hash (never logged/exposed) |
| `Role` | `string` | `UserRole.Client` (`"client"`) or `UserRole.Admin` (`"admin"`) |
| `IsEmailVerified` | `bool` | Required `true` before booking/payment (`DEC-143`) |
| `Status` | `UserStatus` | `Active`, `Closed` (logical closure `008-perfil`) |
| `SecurityVersion` | `int` | Incremented on password reset / email change / closure |
| `EmailVerificationTokenHash` / `EmailVerificationExpiresAtUtc` | `string?` / `DateTime?` | Single-use verification & resend (`005-C`) |
| `PasswordResetTokenHash` / `PasswordResetExpiresAtUtc` | `string?` / `DateTime?` | Single-use password recovery |
| `DeletedAtUtc` | `DateTime?` | Logical deletion timestamp (`RN-30`) |

### `UserProfile` (`UserProfile.cs`)
- `Id`, `UserId` (1:1 FK), `FullName`, `Phone` (`string?`).

### `RefreshToken` (`RefreshToken.cs`)
- `Id`, `UserId`, `FamilyId` (`Guid`), `TokenHash`, `IssuedAtUtc`, `ExpiresAtUtc`, `FamilyExpiresAtUtc`, `ConsumedAtUtc`, `RevokedAtUtc`, `ReplacedByTokenHash`, `SecurityVersion`.

### `DataProtectionKeyRecord` (`DataProtection/DataProtectionKeyRecord.cs`)
- Persists ASP.NET Core Data Protection XML keys in PostgreSQL for stateless production deploys.
