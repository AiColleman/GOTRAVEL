# Data Model: Reservas del Cliente

Source of truth: `src/DMGoTravel.Domain/Modules/Reservations/` and `src/DMGoTravel.Infrastructure/Persistence/Configurations/ReservationsConfiguration.cs`.

## Entities & Value Objects

### `Money` (Value Object — `src/DMGoTravel.Domain/Common/Money.cs`)
- `Amount`: `decimal` (exact 2 decimal places, non-negative)
- `Currency`: `string` (`PEN`)

### `Reservation` (Aggregate Root — `Reservation.cs`)
| Field | Type | Constraints / Notes |
|---|---|---|
| `Id` / `PublicId` | `long` / `Guid` | Internal PK + external UUID |
| `ReservationNumber` | `string` | Unique human-readable code; descending tie-breaker in history (`DEC-037`) |
| `AccountId` | `long` | Owner FK (`User.Id`); never accepted from request body |
| `OfferId` / `DepartureId` | `long` / `long` | Booked offer and departure FKs |
| `Status` | `ReservationStatus` | `Pending`, `Confirmed`, `Completed`, `Cancelled` |
| `PaymentDeadlineAtUtc` | `DateTime` | `CreatedAtUtc + 15 min` (exclusive cutoff, stored per reservation) |
| `ValidationDeadlineAtUtc` | `DateTime` | `CreatedAtUtc + 20 min` (exclusive cutoff for in-flight payment) |
| `ConfirmedAtUtc` | `DateTime?` | Set strictly on validated payment (`002-pagos`) |
| `CompletedAtUtc` | `DateTime?` | Terminal timestamp (`009-administracion-reservas`) |
| `CancelledAtUtc` | `DateTime?` | Cancellation timestamp |
| `CancellationOrigin` | `CancellationOrigin?` | `Client`, `AutoExpiry`, `Admin`, `PaymentRejection` |
| `CancellationReason` | `string?` | Optional/mandatory depending on origin |
| `TouristSubtotal` / `LodgingSubtotal` / `Total` | `Money` | Backend-calculated `PEN` amounts |
| `RowVersion` | `long` | Optimistic concurrency token |

### `ReservationOfferSnapshot` (`ReservationOfferSnapshot.cs`)
- `ReservationId`, `OfferType`, `OfferName`, `DepartureStartsAtUtc`, `DepartureEndsAtUtc`, `Travelers`, `PricePerPerson` (`Money`), `Subtotal` (`Money`).

### `ReservationLodgingSnapshot` (`ReservationLodgingSnapshot.cs`, optional 0..1)
- `ReservationId`, `ProposalId`, `HotelName`, `RoomTypeName`, `Capacity`, `CheckInDate`, `CheckOutDate`, `Nights`, `NightlyRate` (`Money`), `Subtotal` (`Money`).

### `ReservationHold` (`ReservationHold.cs`, 1..N)
- `ReservationId`, `ResourceType` (`"departure"` | `"room_night"`), `ResourceId`, `PeriodDate` (`DateOnly?`), `Quantity`, `State` (`"held"` | `"released"`), `ReleasedAtUtc`.

## State Transitions

```text
[*] ──create──▶ Pending
Pending ──validated payment (< 20m)──▶ Confirmed
Pending ──client cancel (no payment verifying)──▶ Cancelled
Pending ──auto expiry (15m / 20m) or tolerance definitive rejection──▶ Cancelled
Confirmed ──admin complete──▶ Completed (terminal)
Confirmed ──admin cancel (< start, with refund)──▶ Cancelled
```
