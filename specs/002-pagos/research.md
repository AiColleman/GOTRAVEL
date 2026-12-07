# Phase 0 Research: Pagos Electrónicos Culqi, Confirmación y Devoluciones

## Technical Decisions

### 1. Dual HTTP/Simulated Culqi Adapter Pattern
- **Decision**: Implement `CulqiHttpPaymentGateway` and `CulqiHttpRefundGateway` against Culqi's REST API (`POST /charges`, `POST /refunds`) with deterministic local simulation fallback when live `Culqi:SecretKey` is absent in Development/Integration test environments.
- **Rationale**: Enables real production Culqi card and Yape charges while preserving zero-credential automated testability (`AC11`, `ADR-007`).
- **Alternatives considered**: Hardcoding third-party SDK directly in handlers (violates Clean Architecture DIP).

### 2. Webhook Authentication & Idempotency
- **Decision**: Verify Culqi webhooks via `HmacWebhookSignatureVerifier` (requiring real `Culqi:WebhookSecret` outside Development) and deduplicate via unique `(Provider, ExternalEventId)` constraint on `ProcessedWebhookEvent`.
- **Rationale**: Prevents spoofed payment confirmations (`RS08`) and duplicate confirmations/notifications (`RN-15`, `RN-16`).
- **Alternatives considered**: Trusting frontend checkout callbacks alone (insecure; violates `RN-14`).

### 3. Post-Payment Non-Rollback Audit & Notification Recovery
- **Decision**: When an irreversible external payment confirmation arrives, queue customer receipt via `NotificationDelivery` outbox and fall back to `PendingAuditEntry` if primary `AuditLog` persistence transiently fails.
- **Rationale**: Upholds `AC02` and `DEC-163` — a confirmed payment is never rolled back due to auxiliary email/audit issues.
- **Alternatives considered**: Rolling back the payment confirmation transaction on email failure (loses verified charge state).
