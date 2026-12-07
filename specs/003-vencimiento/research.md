# Phase 0 Research: Vencimiento Automático y Liberación de Disponibilidad

## Technical Decisions

### 1. Polling Cadence & ≤60-Second SLA (`DEC-034`)
- **Decision**: Run `ReservationExpiryWorker` (`BackgroundService`) with a configurable polling interval clamped between 5 and 60 seconds (default 30s), querying PostgreSQL for `pending` reservations whose applicable deadline (`PaymentDeadlineAtUtc` without active payment, or `ValidationDeadlineAtUtc` with in-flight payment) has elapsed.
- **Rationale**: Meets the ≤60-second cutoff-to-commit requirement deterministically (verified by `ReservationExpiryTests.Expiry_Worker_ShouldCommitWithin60Seconds`) without adding Hangfire infrastructure complexity.
- **Alternatives considered**: Hangfire recurring cron (minimum 1-minute cron granularity risks breaching 60s SLA without extra delayed-job orchestration); database triggers (breaks Clean Architecture).

### 2. Idempotent Hold Release & Race Protection
- **Decision**: Execute `ProcessExpiredReservationsCommand` per expired reservation inside `IUnitOfWork` checking `Reservation.Status == Pending`, transitioning `ReservationHold.State` from `held` to `released` once, and catching `DbUpdateConcurrencyException` if a payment confirmation or client cancellation committed concurrently.
- **Rationale**: Prevents double-release of tourist seats or hotel rooms and cleanly resolves concurrent expiry vs webhook arrival.
- **Alternatives considered**: Bulk SQL `UPDATE` bypassing domain invariants (would skip `ReservationHold` tracking and `AuditLog` entries).
