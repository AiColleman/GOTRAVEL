# Phase 0 Research: Reservas del Cliente

## Technical Decisions

### 1. Concurrency Control for Last Seat & Last Room (`AC07`, `RN-07`)
- **Decision**: Use PostgreSQL atomic transactions (`IUnitOfWork`) combined with optimistic concurrency tokens (`RowVersion`) on `TourDeparture`, `RoomInventoryNight`, and `Reservation`, returning `409 Conflict` (`ProblemDetails`) when concurrent updates exhaust remaining capacity.
- **Rationale**: Prevents overselling and negative inventory without external locks or Redis, verified directly against PostgreSQL 16 in `Sprint2QualityAttributeTests.Concurrency_LastTouristSeat_ShouldPreventOverselling` and `HotelAndLodgingReservationTests`.
- **Alternatives considered**: Distributed Redis locks (rejected by Constitution III & V1 scope constraints); pessimistic table-level locks (unnecessary throughput bottleneck).

### 2. Historical Price & Schedule Preservation (`RN-02`, `RP03`)
- **Decision**: Persist dedicated immutable child records (`ReservationOfferSnapshot`, `ReservationLodgingSnapshot`) alongside `Reservation` storing `OfferName`, `PricePerPerson`, `DepartureStartsAtUtc`, `HotelName`, `RoomTypeName`, `Capacity`, `CheckInDate`, `CheckOutDate`, `Nights`, `NightlyRate`, and `Money` subtotals in `PEN`.
- **Rationale**: Decouples historical reservations from later catalog edits, discount removals, hotel schedule changes, or logical deactivations.
- **Alternatives considered**: Reading current catalog prices on query (violates `RN-02`); temporal tables (added DB complexity without domain encapsulation).

### 3. Single-Release Idempotency & Cancel/Payment Precedence (`DEC-033`, `RN-21`)
- **Decision**: Track each resource lock in `ReservationHold` (`State`: `held` → `released` with `ReleasedAtUtc`), pair with `IdempotencyBehavior` (`Idempotency-Key`), and increment `Reservation.RowVersion` on `MarkPaymentStarted` before external gateway calls so concurrent cancel vs payment initiation resolves deterministically with one winner.
- **Rationale**: Guarantees holds are never released twice and eliminates cancel-vs-charge race conditions (`ReservationPaymentPrecedenceTests`).
- **Alternatives considered**: Boolean flag on `Reservation` alone (insufficient auditability for multi-night hotel holds).

### 4. Owner Isolation Semantics (`DEC-014`, `DEC-022`)
- **Decision**: Query reservations scoped by authenticated `ICurrentUser.UserId` and return `404 Not Found` (`ProblemDetails`) for non-owned IDs without disclosing whether the reservation exists.
- **Rationale**: Prevents ID enumeration while keeping `admin` endpoints cleanly separated in `009-administracion-reservas`.
- **Alternatives considered**: Returning `403 Forbidden` on foreign IDs (leaks resource existence; explicitly ruled out by `DEC-022`).
