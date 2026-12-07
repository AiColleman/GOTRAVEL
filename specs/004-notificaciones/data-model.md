# Data Model: Notificaciones

Source of truth: `src/DMGoTravel.Domain/Modules/Notifications/` and `src/DMGoTravel.Infrastructure/Persistence/Configurations/NotificationConfiguration.cs`.

## Entities

### `NotificationDelivery` (`NotificationDelivery.cs`)
- `Id` / `PublicId`, `Template`, `RecipientEmail`, `RecipientMasked`, `Subject`, `BodySummary`, `Status` (`pending`, `sent`, `delivered`, `failed`, `bounced`), `Provider` (`"resend"`), `ProviderMessageId`, `RetryCount`, `NextRetryAtUtc`, `LastError`, `CorrelationId`, `SentAtUtc`, `DeliveredAtUtc`.

### `NotificationIncident` (`NotificationIncident.cs`)
- `Id` / `PublicId`, `DeliveryId`, `DeliveryPublicId`, `Type` (`delivery_failed`, `bounced`, `complained`, operational alerts), `Status` (`open`, `resolved`), `RecipientMasked`, `Detail`, `ResolvedAtUtc`, `ResolvedByAdminId`.
