# Data Model: Clientes, Auditoría y Exportación CSV

Source of truth: `src/DMGoTravel.Domain/Modules/Audit/` and `src/DMGoTravel.Domain/Modules/Exports/`.

## Entities

- **`AuditLog`**: `Id`, `Origin`, `OperationId`, `ActorType` (`human`/`system`/`unidentified`), `ActorId`, `Action`, `EntityType`, `EntityId`, `OccurredAtUtc`, `RecordedAtUtc`, `CorrelationId`, `Result` (`success`/`failure`), `ChangesJson`. Append-only; no update/delete methods.
- **`PendingAuditEntry`**: Same audit payload + `Status` (`pending`/`recovered`/`failed`), `RetryCount`, `MaxRetries` (5), `NextRetryAtUtc`, `RecoveredAtUtc`, `LastError`.
- **`ExportJob`**: `Id`, `PublicId`, `Kind` (`clients`/`audit`), `Status`, `RequestedByPublicId`, `ReferenceAtUtc`, `ExpiresAtUtc`, `FileName`, `CsvContent`, `SnapshotContent`, `RowCount`, `ContentHash`, `FiltersJson`.
