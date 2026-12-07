# Phase 0 Research: Catálogo Turístico (Tours y Paquetes)

## Technical Decisions

### 1. Safe Decorator Caching for Public Catalog (`AC01`, `RP06`)
- **Decision**: Wrap `OfferRepository` with `CachedOfferRepository` (`IMemoryCache`, default 30s TTL, configurable via `Caching:EnablePublicCatalogCache`) strictly for descriptive public catalog queries, invalidated via `ICacheInvalidator` on any admin catalog mutation.
- **Rationale**: Delivers `54.34 ms` p95 latency at 50 VUs and `0.00%` 5xx at 2,000 VUs without introducing Redis (excluded by V1 scope) and without ever trusting cache for reservation seat availability (`RP06`).
- **Alternatives considered**: Redis distributed cache (excluded in V1 by ADR/restrictions); uncached DB hits on every landing page render (higher DB load under spike traffic).

### 2. Optimistic Concurrency & Reservation Protection on Admin Edits
- **Decision**: Expose `ETag` / `If-Match` on admin catalog updates and enforce domain/repository guards rejecting capacity reductions below `CapacityCommitted`, schedule changes on departures with `pending`/`confirmed` bookings, and itinerary updates when any departure has active bookings.
- **Rationale**: Prevents silent lost updates between concurrent admins and guarantees contractual integrity for existing bookings (`DEC-025`, `DEC-068`, `DEC-090`).
- **Alternatives considered**: Allowing schedule/itinerary edits to silently overwrite existing customer commitments (violates `RN-02` and `DEC-068`).
