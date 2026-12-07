# API Contract: Administración de Reservas

**OpenAPI Source**: `sdd/diseno/openapi/dmgo-api-v1.yaml`
**Implementation**: `src/DMGoTravel.Api/Endpoints/AdminReservationEndpoints.cs`

## Endpoints (`Bearer JWT`, role `admin`)

| Method | Route | Headers | Purpose |
|---|---|---|---|
| `GET` | `/api/v1/admin/reservations` | — | Paginated list with AND filters (`status`, `fromDate`, `toDate`, `clientEmail`, `clientId`, `reservationId`, `offerId`, `hotelId`, `page`, `pageSize`) |
| `GET` | `/api/v1/admin/reservations/{id:guid}` | — | Detailed operational view (snapshots, payments, refund cases, `ETag`) |
| `POST` | `/api/v1/admin/reservations/{id:guid}/cancel` | `Idempotency-Key`, `If-Match` | Cancel `confirmed` reservation strictly before service start (`{ reason }`) |
| `POST` | `/api/v1/admin/reservations/{id:guid}/complete` | `Idempotency-Key`, `If-Match` | Mark `confirmed` reservation `completed` strictly after service end (`{ confirmServiceEnded: true }`) |
