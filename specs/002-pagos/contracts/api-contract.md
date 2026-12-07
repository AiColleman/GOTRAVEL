# API Contract: Pagos y Devoluciones

**OpenAPI Source**: `sdd/diseno/openapi/dmgo-api-v1.yaml`
**Implementation**: `src/DMGoTravel.Api/Endpoints/PaymentEndpoints.cs`, `WebhookEndpoints.cs`, `AdminRefundEndpoints.cs`

## Endpoints

| Method | Route | Auth / Role | Headers | Purpose |
|---|---|---|---|---|
| `POST` | `/api/v1/reservations/{id:guid}/payments` | Bearer JWT (`client`, owner) | `Idempotency-Key` | Start Culqi card/Yape payment for `pending` reservation |
| `GET` | `/api/v1/payments/{id:guid}` | Bearer JWT (`client`, owner) | — | Query payment attempt status (`verifying`, `succeeded`, `rejected`, `observed`) |
| `POST` | `/api/v1/webhooks/culqi` | HMAC-SHA256 signature | Signature header | Idempotent reconciliation of Culqi charge events |
| `GET` | `/api/v1/admin/refund-cases` | Bearer JWT (`admin`) | — | List paginated refund cases with SLA/status filters |
| `GET` | `/api/v1/admin/refund-cases/{id:guid}` | Bearer JWT (`admin`) | — | Get refund case detail and evidence |
| `POST` | `/api/v1/admin/refund-cases/{id:guid}/authorize` | Bearer JWT (`admin`) | `Idempotency-Key` | Authorize and execute Culqi refund |
| `POST` | `/api/v1/admin/refund-cases/{id:guid}/retry` | Bearer JWT (`admin`) | `Idempotency-Key` | Retry failed/unknown refund case |

## Error Contracts (`application/problem+json`)

- `400 Bad Request`: Unsupported payment method (e.g., PagoEfectivo), missing token/fields.
- `401 Unauthorized` / `403 Forbidden`: Invalid webhook HMAC signature or non-admin refund call.
- `404 Not Found`: Foreign or nonexistent reservation/payment/refund ID.
- `409 Conflict`: `payment_not_payable` (expired ≥ 15m, already cancelled/confirmed, or another payment in verification), `refund_authorization_conflict` (already executed).
