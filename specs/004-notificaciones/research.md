# Phase 0 Research: Notificaciones y Comprobantes por Correo

## Technical Decisions

### 1. Transactional Outbox Pattern (`ADR-008`, `AC02`)
- **Decision**: Persist outbound notifications as `NotificationDelivery` rows inside PostgreSQL and dispatch asynchronously via `NotificationDispatchWorker` (`BackgroundService`) calling `ResendHttpEmailSender`.
- **Rationale**: Ensures payment confirmations and auth flows never block or roll back when Resend is slow or unreachable, while providing automatic retries and complete delivery history.
- **Alternatives considered**: Synchronous HTTP send during webhook/request execution (creates failure coupling); external message broker like RabbitMQ (excluded by V1 scope constraints).

### 2. Svix Webhook Verification & Privacy Masking
- **Decision**: Verify Resend webhooks (`email.delivered`, `email.bounced`, `email.complained`) with Svix signatures in `HmacWebhookSignatureVerifier`, deduplicate via `ProcessedWebhookEvent`, and mask email addresses (`RecipientMasked`) in `NotificationIncident` DTOs.
- **Rationale**: Prevents forged bounce events and limits PII exposure in operational incident logs (`AC05`).
- **Alternatives considered**: Polling Resend API for delivery status (higher latency and API quota usage).
