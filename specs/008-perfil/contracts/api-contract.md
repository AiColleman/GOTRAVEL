# API Contract: Perfil y Baja Lógica

**OpenAPI Source**: `sdd/diseno/openapi/dmgo-api-v1.yaml`
**Implementation**: `src/DMGoTravel.Api/Endpoints/ProfileEndpoints.cs`

## Endpoints (`Bearer JWT`, active authenticated owner)

| Method | Route | Headers | Purpose |
|---|---|---|---|
| `GET` | `/api/v1/profile` | — | Retrieve authenticated user profile, verification & pending email change |
| `PUT` | `/api/v1/profile` | `If-Match` | Update `fullName` and optional `phone` |
| `POST` | `/api/v1/profile/email-change` | `Idempotency-Key` | Request verified email change (replaces prior pending request) |
| `POST` | `/api/v1/profile/email-change/confirm` | — | Confirm email change token, revoke all sessions, notify old & new email |
| `POST` | `/api/v1/profile/closure` | `Idempotency-Key` | Request logical account closure (blocked if active bookings/payments/refunds or `admin`) |

## Error Contracts (`application/problem+json`)

- `400 Bad Request`: Blank `fullName`, invalid email format, missing explicit confirmation.
- `409 Conflict`: `email_already_registered`, `email_change_confirm_conflict`, `account_closure_blocked` (with blocking references).
- `403 Forbidden`: Attempting closure on an `admin` account.
