# API Contract: Notificaciones y Webhooks Resend

**OpenAPI Source**: `sdd/diseno/openapi/dmgo-api-v1.yaml`
**Implementation**: `src/DMGoTravel.Api/Endpoints/WebhookEndpoints.cs`, `AdminNotificationEndpoints.cs`

## Endpoints

| Method | Route | Auth / Role | Headers | Purpose |
|---|---|---|---|---|
| `POST` | `/api/v1/webhooks/resend` | Svix signature | `svix-id`, `svix-timestamp`, `svix-signature` | Ingest delivery/bounce/complaint events idempotently |
| `GET` | `/api/v1/admin/notification-incidents` | Bearer JWT (`admin`) | — | List paginated notification incidents (masked emails) |
| `GET` | `/api/v1/admin/notification-incidents/{id:guid}` | Bearer JWT (`admin`) | — | Get notification incident detail |
| `POST` | `/api/v1/admin/notification-deliveries/{id:guid}/resend` | Bearer JWT (`admin`) | `Idempotency-Key` | Trigger single audited manual resend of failed delivery |
