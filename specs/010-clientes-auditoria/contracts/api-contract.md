# API Contract: Clientes, Auditoría y Exportación CSV

**OpenAPI Source**: `sdd/diseno/openapi/dmgo-api-v1.yaml`
**Implementation**: `src/DMGoTravel.Api/Endpoints/AdminClientEndpoints.cs`, `AuditEndpoints.cs`, `AdminExportEndpoints.cs`

## Endpoints (`Bearer JWT`, role `admin`)

| Method | Route | Headers | Purpose |
|---|---|---|---|
| `GET` | `/api/v1/admin/clients` | — | Paginated read-only clients list with filters & closed-account PII redaction |
| `GET` | `/api/v1/admin/clients/{id:guid}` | — | Read-only client detail + reservation count |
| `GET` | `/api/v1/admin/audit` | — | Paginated append-only audit query with combined filters |
| `GET` | `/api/v1/admin/audit/{id:guid}` | — | Audit entry detail (sanitized projection) |
| `POST` | `/api/v1/admin/exports/clients` | `Idempotency-Key` | Create snapshot-consistent clients CSV export job |
| `POST` | `/api/v1/admin/exports/audit` | `Idempotency-Key` | Create snapshot-consistent audit CSV export job |
| `GET` | `/api/v1/admin/exports/{id:guid}` | — | Get export job status, row count, reference timestamp & expiry |
| `GET` | `/api/v1/admin/exports/{id:guid}/download` | — | Download `text/csv` (re-checks `admin` permission & concurrent closure PII redaction; `X-Export-Reference-At`, `410 Gone` if expired) |
