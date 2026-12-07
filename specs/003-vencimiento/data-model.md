# Data Model: Vencimiento Automático

Source of truth: `src/DMGoTravel.Domain/Modules/Reservations/Reservation.cs`, `ReservationHold.cs`, and `src/DMGoTravel.Domain/Modules/Audit/AuditLog.cs`.

## Key Fields Used

- **`Reservation`**:
  - `Status`: Eligible only when `ReservationStatus.Pending`.
  - `PaymentDeadlineAtUtc`: Exclusive 15-minute cutoff (applies when no on-time payment is in verification).
  - `ValidationDeadlineAtUtc`: Exclusive 20-minute cutoff (applies when an on-time payment is in verification or observed).
  - `CancellationOrigin`: Set to `CancellationOrigin.AutoExpiry`.
  - `CancelledAtUtc`: UTC commit timestamp.
  - `RowVersion`: Optimistic concurrency guard.
- **`ReservationHold`**:
  - `State`: `"held"` → `"released"` (only transitions once; `ReleasedAtUtc` recorded).
  - Releases `TourDeparture.CapacityCommitted` and `RoomInventoryNight.QuantityCommitted`.
- **`AuditLog`**:
  - `ActorType = "system"`, `Action = "reservation.auto_cancelled"`, `EntityType = "reservation"`, `EntityId`, `OccurredAtUtc`, `ChangesJson`.
