# API Contract: Reportes Administrativos

**OpenAPI Source**: `sdd/diseno/openapi/dmgo-api-v1.yaml`
**Implementation**: `src/DMGoTravel.Api/Endpoints/AdminReportEndpoints.cs`

## Endpoints (`Bearer JWT`, role `admin`)

| Method | Route | Headers | Purpose |
|---|---|---|---|
| `POST` | `/api/v1/admin/reports` | `Idempotency-Key` | Capture operational & financial report snapshot for Peru-time period + optional `offerId`/`hotelId` |
| `GET` | `/api/v1/admin/reports/{id:guid}` | — | Retrieve report summary, metadata & `X-Report-Reference-At` |
| `GET` | `/api/v1/admin/reports/{id:guid}/rows` | — | Paginated PII-free operational reservation rows from snapshot |
| `POST` | `/api/v1/admin/reports/{id:guid}/pdf` | `Idempotency-Key` | Generate PDF 1.4 binary from captured snapshot |
| `GET` | `/api/v1/admin/reports/{id:guid}/pdf` | — | Download `application/pdf` with `Content-Disposition` & `X-Report-Reference-At` (`410 Gone` if expired) |
