# API Contract: Movilidad Informativa

**OpenAPI Source**: `sdd/diseno/openapi/dmgo-api-v1.yaml`
**Implementation**: `src/DMGoTravel.Api/Endpoints/MobilityEndpoints.cs` (+ `PUT /api/v1/admin/mobility/{id:guid}/image` in `MediaEndpoints.cs`)

## Public Endpoint (Anonymous)

| Method | Route | Purpose |
|---|---|---|
| `GET` | `/api/v1/mobility` | Return all active mobility categories alphabetically (no prices/bookings/pagination) |

## Admin Endpoints (`Bearer JWT`, role `admin`)

| Method | Route | Headers | Purpose |
|---|---|---|---|
| `GET` | `/api/v1/admin/mobility` | — | Paginated admin listing (active + inactive) |
| `POST` | `/api/v1/admin/mobility` | `Idempotency-Key` | Create mobility category (starts inactive) |
| `GET` | `/api/v1/admin/mobility/{id:guid}` | — | Get mobility category admin detail + `ETag` |
| `PUT` | `/api/v1/admin/mobility/{id:guid}` | `If-Match` | Edit category metadata (validates completeness if active) |
| `PUT` | `/api/v1/admin/mobility/{id:guid}/image` | `If-Match` | Upload/replace single main image (`012-multimedia`) |
| `POST` | `/api/v1/admin/mobility/{id:guid}/activate` | `If-Match` | Activate complete unique-named category |
| `POST` | `/api/v1/admin/mobility/{id:guid}/deactivate` | `If-Match` | Deactivate category hiding from public while keeping editable |
