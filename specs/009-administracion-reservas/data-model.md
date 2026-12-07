# Data Model: Administración de Reservas

Source of truth: `src/DMGoTravel.Domain/Modules/Reservations/Reservation.cs`, `ReservationHold.cs`, and `src/DMGoTravel.Domain/Modules/Payments/RefundCase.cs`.

## Transitions Managed

- **`Confirmed → Completed`**: Sets `Status = ReservationStatus.Completed`, `CompletedAtUtc`, increments `RowVersion`, appends `AuditLog`. Requires `nowUtc >= effectiveEndUtc` and explicit `confirmServiceEnded = true`.
- **`Confirmed → Cancelled`**: Sets `Status = ReservationStatus.Cancelled`, `CancelledAtUtc`, `CancellationOrigin = CancellationOrigin.Admin`, mandatory non-empty `CancellationReason`, releases active `ReservationHold` records once, creates `RefundCase` for full confirmed payment amount, enqueues `NotificationDelivery`, appends `AuditLog`. Requires `nowUtc < effectiveStartUtc`.
