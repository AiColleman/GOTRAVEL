# API Contract: Reservas del Cliente

**OpenAPI Source**: `sdd/diseno/openapi/dmgo-api-v1.yaml` (served live at `GET /openapi/v1.yaml` and `GET /swagger`)
**Implementation**: `src/DMGoTravel.Api/Endpoints/ReservationEndpoints.cs`

## Endpoints

| Method | Route | Auth / Role | Headers | Purpose |
|---|---|---|---|---|
| `POST` | `/api/v1/reservations` | Bearer JWT (`client`, verified email) | `Idempotency-Key` (required) | Create simple or composite `pending` reservation |
| `GET` | `/api/v1/reservations` | Bearer JWT (`client`) | — | Paginated own reservation history (`page`, default `pageSize=10`) |
| `GET` | `/api/v1/reservations/{id:guid}` | Bearer JWT (`client`, owner) | — | Get own reservation detail including deadlines, totals & snapshots |
| `POST` | `/api/v1/reservations/{id:guid}/cancel` | Bearer JWT (`client`, owner) | `Idempotency-Key` (required) | Idempotently cancel own `pending` reservation and release holds |

## Key Request & Response Contracts

- **Create Request**: `{ departureId, travelers, lodging?: { proposalId, roomTypeId } }`. Client-supplied prices, owner IDs, or statuses are never accepted.
- **Create Response (`201 Created`)**: Reservation DTO with `id`, `reservationNumber`, `status: "pending"`, `paymentDeadlineAtUtc`, `validationDeadlineAtUtc`, `currency: "PEN"`, `touristSubtotal`, `lodgingSubtotal`, `total`, `offerSnapshot`, optional `lodgingSnapshot` (including `capacity` and `travelers`).
- **List Response (`200 OK`)**: `{ items, page, pageSize, totalCount, totalPages, message? }` (`"No hay reservas en esta página"` when empty valid page).
- **Error Responses (RFC 7807 `application/problem+json`)**:
  - `400 Bad Request`: Invalid page (`"Número de página no válido"`), non-positive travelers, invalid input.
  - `401 Unauthorized` / `403 Forbidden`: Unauthenticated or unverified email (`email_not_verified`).
  - `404 Not Found`: Unknown or foreign reservation ID (never leaks existence).
  - `409 Conflict`: Insufficient seats/rooms (`reservation_unavailable`), payment under verification (`reservation_cancel_conflict`), or non-`pending` cancellation.
