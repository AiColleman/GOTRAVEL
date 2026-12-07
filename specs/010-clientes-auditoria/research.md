# Phase 0 Research: Clientes, Auditoría y Exportación CSV

## Technical Decisions

### 1. Dual Audit Durability Strategy (Fail-Closed vs Outbox Recovery)
- **Decision**: Standard controllable mutations invoke `IAuditWriter` inside `IUnitOfWork` (failing the transaction if audit write fails), while irreversible external payment events fall back to `PendingAuditEntry` recovered by `PendingAuditRecoveryWorker`.
- **Rationale**: Satisfies both `DEC-162` (never apply controllable mutation without audit) and `DEC-166` (never lose/roll back an already-executed Culqi charge).
- **Alternatives considered**: Best-effort logging only (violates `AC09` & `DEC-162`); rolling back webhook payments on audit glitch (violates `AC02` & `DEC-166`).

### 2. Snapshot-Consistent & Formula-Safe CSV Generation (`DEC-160`, `DEC-168`)
- **Decision**: Capture `SnapshotContent` + `ReferenceAtUtc` + `ContentHash` on `ExportJob` at request time, format fields through `CsvFieldFormatter` (neutralizing `=`, `+`, `-`, `@` spreadsheet formulas), and apply live `admin` permission check + concurrent account-closure PII redaction on `DownloadExportQuery`.
- **Rationale**: Prevents row drift during download, blocks CSV formula injection (`AC04`), and ensures privacy redaction takes effect immediately if a client closes their account before download (`DEC-168`).
- **Alternatives considered**: Streaming live DB rows at download time (violates `DEC-164` reference-time consistency).
