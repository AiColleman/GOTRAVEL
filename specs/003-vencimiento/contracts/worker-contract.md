# Internal Worker & Command Contract: Vencimiento Automático

**Implementation**: `src/DMGoTravel.Infrastructure/Services/ReservationExpiryWorker.cs` → `src/DMGoTravel.Application/Features/Reservations/ExpireReservations/ProcessExpiredReservationsCommand.cs`

## Execution Contract

- **Trigger**: Hosted `BackgroundService` registered in `DMGoTravel.Infrastructure/DependencyInjection.cs` (`AddHostedService<ReservationExpiryWorker>()`).
- **Interval**: Configurable via `OperationalParameters:ExpiryPollIntervalSeconds` (clamped `5..60` seconds; default `30` seconds).
- **Command**: `ProcessExpiredReservationsCommand` dispatched via `IMediator` inside a fresh DI scope per cycle.
- **Selection Rule**: `Status == Pending` AND (`(no verifying/observed payment AND nowUtc >= PaymentDeadlineAtUtc)` OR `(nowUtc >= ValidationDeadlineAtUtc)`).
- **Observable Side Effects**:
  1. `Reservation.Status` → `Cancelled` (`CancellationOrigin.AutoExpiry`).
  2. Active `ReservationHold` records → `released`; `TourDeparture.CapacityCommitted` and `RoomInventoryNight.QuantityCommitted` decremented once.
  3. `AuditLog` appended with `action: "reservation.auto_cancelled"`, `actorType: "system"`.
- **No External Public HTTP Endpoint**: Expiration is strictly internal and non-triggerable by clients.
