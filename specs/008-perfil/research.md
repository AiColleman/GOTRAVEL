# Phase 0 Research: Perfil y Baja Lógica

## Technical Decisions

### 1. Single Active Email-Change Slot on `User`
- **Decision**: Persist `PendingEmail`, `PendingNormalizedEmail`, `EmailChangeTokenHash`, `EmailChangeRequestedAtUtc`, and `EmailChangeExpiresAtUtc` directly on `User` (`20261123204500_AddEmailChangeRequest.cs`), overwriting prior pending requests atomically whenever a new valid request is accepted.
- **Rationale**: Enforces `DEC-185` (only the latest valid request remains usable) with zero stale-token accumulation and atomic rollback on failure.
- **Alternatives considered**: Separate multi-row email-change history table (extra cleanup/locking complexity for a single active request invariant).

### 2. Live Financial Blocker Check on Logical Closure (`DEC-182`)
- **Decision**: Query active `pending`/`confirmed` reservations, verifying/observed payments, and open `RefundCase` records inside `RequestAccountClosureCommand` before transitioning `User.Status = UserStatus.Closed`, bumping `SecurityVersion`, revoking all `RefreshToken` rows, and clearing pending verification/reset/email-change tokens.
- **Rationale**: Prevents account closure from stranding active bookings or refunds while keeping historical data intact for `010-clientes-auditoria`.
- **Alternatives considered**: Auto-cancelling reservations during closure (explicitly prohibited by `DEC-182`).
