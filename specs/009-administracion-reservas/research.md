# Phase 0 Research: Administración de Reservas

## Technical Decisions

### 1. Historical Component Window Evaluation (`DEC-151`, `DEC-170`)
- **Decision**: Compute effective service start as `min(OfferSnapshot.DepartureStartsAtUtc, LodgingSnapshot.CheckInUtc)` and effective service end as `max(OfferSnapshot.DepartureEndsAtUtc, LodgingSnapshot.CheckOutUtc)` from historical snapshots rather than live catalog rows.
- **Rationale**: Prevents post-booking catalog edits from distorting cancellation or completion eligibility.
- **Alternatives considered**: Reading live `TourDeparture` timestamps (violates `RN-02`).

### 2. Atomic Local Cancellation + Decoupled External Refund
- **Decision**: Commit `Reservation.Status = Cancelled`, single-release of `ReservationHold`, `RefundCase` creation (`status: open`), outbox notification enqueue, and `AuditLog` in one local transaction, delegating external Culqi refund execution to explicit admin authorization in `002-pagos`.
- **Rationale**: Keeps local inventory release immediate and consistent while respecting `DEC-124` (no automatic refund execution without explicit admin authorization).
- **Alternatives considered**: Calling Culqi refund inline during cancellation transaction (couples DB transaction to external network latency).
