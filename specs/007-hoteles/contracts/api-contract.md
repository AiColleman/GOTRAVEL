# API Contract: Hoteles y Alojamiento

**OpenAPI Source**: `sdd/diseno/openapi/dmgo-api-v1.yaml`
**Implementation**: `src/DMGoTravel.Api/Endpoints/HotelEndpoints.cs`

## Public Endpoints (Anonymous)

| Method | Route | Purpose |
|---|---|---|
| `GET` | `/api/v1/hotels` | List all active hotels alphabetically (includes availability badge) |
| `GET` | `/api/v1/hotels/{id:guid}` | Get active hotel detail, services, gallery, and active room types (`404` if hidden) |
| `GET` | `/api/v1/departures/{departureId:guid}/lodging` | List active lodging proposals linked to departure with active room types and stock |

## Admin Endpoints (`Bearer JWT`, role `admin`)

| Method | Route | Headers | Purpose |
|---|---|---|---|
| `GET` | `/api/v1/admin/hotels` | — | Paginated admin hotels list |
| `POST` | `/api/v1/admin/hotels` | `Idempotency-Key` | Create hotel (starts inactive) |
| `PUT` | `/api/v1/admin/hotels/{id:guid}` | `If-Match` | Update hotel details and services |
| `POST` | `/api/v1/admin/hotels/{id:guid}/activate` | `If-Match` | Activate complete unique-named hotel |
| `POST` | `/api/v1/admin/hotels/{id:guid}/deactivate` | `If-Match` | Deactivate hotel preserving existing bookings |
| `POST` | `/api/v1/admin/hotels/{id:guid}/room-types` | `Idempotency-Key` | Create room type (capacity + single `PEN` base rate) |
| `PUT` | `/api/v1/admin/hotels/{id:guid}/room-types/{roomTypeId:guid}` | `If-Match` | Update or deactivate room type |
| `PUT` | `/api/v1/admin/room-types/{id:guid}/inventory` | `If-Match` | Set per-night inventory (rejects reduction `< QuantityCommitted`) |
| `POST` | `/api/v1/admin/lodging-proposals` | `Idempotency-Key` | Create departure-linked lodging proposal |
| `PUT` | `/api/v1/admin/lodging-proposals/{id:guid}` | `If-Match` | Update/adjust proposal dates or active status |
