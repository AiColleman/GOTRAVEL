# Data Model: Pagos y Devoluciones

Source of truth: `src/DMGoTravel.Domain/Modules/Payments/` and `src/DMGoTravel.Infrastructure/Persistence/Configurations/PaymentsConfiguration.cs`.

## Entities

### `PaymentAttempt` (`PaymentAttempt.cs`)
- `Id` / `PublicId`, `ReservationId`, `AccountId`, `Method` (`"card"` | `"yape"` from `PaymentMethod`), `Amount` (`Money` in `PEN`), `Status` (`PaymentStatus`: `Created`, `PendingVerification`, `Succeeded`, `Rejected`, `Observed`), `ProviderRequestRef`, `CreatedAtUtc`.

### `ExternalPayment` (`ExternalPayment.cs`)
- `Id` / `PublicId`, `Provider` (`"culqi"`), `ProviderTransactionId` (unique per provider), `AttemptId`, `ReservationId`, `Amount` (`Money`), `Status`, `OccurredAtUtc`.

### `ProcessedWebhookEvent` (`ProcessedWebhookEvent.cs`)
- `Id`, `Provider`, `ExternalEventId` (unique per provider), `EventType`, `ProcessedAtUtc`.

### `RefundCase` (`RefundCase.cs`)
- `Id` / `PublicId`, `ReservationId`, `PaymentAttemptId`, `ExternalPaymentId`, `Amount` (`Money`), `Status` (`open`, `authorized`, `executed`, `failed`), `Reason` (late payment, duplicate charge, observed mismatch, admin cancellation), `Provider` (`"culqi"`), `ProviderRefundId`, `AuthorizedByAdminId`, `AuthorizedAtUtc`, `ExecutedAtUtc`, `LastError`, `EvidenceJson`.

## Key State Transitions

```text
PaymentAttempt: Created ──▶ PendingVerification ──▶ Succeeded | Rejected | Observed
RefundCase:     open ──admin authorize──▶ executed | failed ──admin retry──▶ executed
```
