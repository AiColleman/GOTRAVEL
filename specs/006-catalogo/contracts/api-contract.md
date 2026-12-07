# API Contract: Catálogo Turístico

**OpenAPI Source**: `sdd/diseno/openapi/dmgo-api-v1.yaml`
**Implementation**: `src/DMGoTravel.Api/Endpoints/CatalogEndpoints.cs`, `AdminCatalogEndpoints.cs`

## Public Endpoints (Anonymous)

| Method | Route | Query Params | Purpose |
|---|---|---|---|
| `GET` | `/api/v1/catalog/{type}` | `page`, `pageSize`, `minPrice`, `maxPrice`, `minDuration`, `maxDuration`, `durationUnit`, `fromDate`, `toDate`, `destination` | List active visible `tours` or `packages` alphabetically with combinable filters |
| `GET` | `/api/v1/catalog/{type}/{id:guid}` | — | Get full active offer detail, gallery, itinerary, and reservable departures (`404` if hidden/missing) |

## Admin Endpoints (`Bearer JWT`, role `admin`)

| Method | Route | Headers | Purpose |
|---|---|---|---|
| `GET` | `/api/v1/admin/catalog/{type}` | — | Paginated admin listing (active + inactive) |
| `POST` | `/api/v1/admin/catalog/{type}` | `Idempotency-Key` | Create offer (starts inactive) |
| `PUT` | `/api/v1/admin/catalog/{type}/{id:guid}` | `If-Match` | Update offer details (preserves completeness for active offers) |
| `POST` | `/api/v1/admin/catalog/{type}/{id:guid}/activate` | `If-Match` | Activate complete unique-named offer |
| `POST` | `/api/v1/admin/catalog/{type}/{id:guid}/deactivate` | `If-Match` | Deactivate offer preserving existing bookings |
| `PUT` | `/api/v1/admin/catalog/{type}/{id:guid}/pricing` | `If-Match` | Update offer base normal/discounted `PEN` pricing |
| `PUT` | `/api/v1/admin/catalog/{type}/{id:guid}/itinerary` | `If-Match` | Replace shared day-by-day itinerary (blocked if active bookings exist) |
| `POST` | `/api/v1/admin/catalog/{type}/{id:guid}/departures` | `Idempotency-Key` | Create future departure for offer |
| `PUT` | `/api/v1/admin/catalog/{type}/{id:guid}/departures/{departureId:guid}` | `If-Match` | Update departure capacity/schedule/status (respects `DEC-025`, `DEC-068`) |
| `PUT` | `/api/v1/admin/catalog/{type}/{id:guid}/departures/{departureId:guid}/pricing` | `If-Match` | Update departure-specific normal/discounted price |
