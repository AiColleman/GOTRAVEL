# Data Model: Reportes Administrativos

Source of truth: `src/DMGoTravel.Domain/Modules/Reports/ReportSnapshot.cs` and `src/DMGoTravel.Infrastructure/Persistence/Configurations/ReportConfiguration.cs`.

## Entity: `ReportSnapshot`

| Field | Type | Notes |
|---|---|---|
| `Id` / `PublicId` | `long` / `Guid` | Internal PK + external UUID |
| `RequestedByPublicId` | `Guid` | Requesting `admin` public ID |
| `ReferenceAtUtc` | `DateTime` | Authoritative snapshot timestamp (returned in `X-Report-Reference-At`) |
| `ExpiresAtUtc` | `DateTime` | Expiration cutoff (`410 Gone` after expiry) |
| `Status` | `string` | Snapshot status (`completed`, etc.) |
| `PdfStatus` | `string` | `not_requested`, `ready`, `failed` |
| `RowsCount` | `int` | Count of distinct operational reservations |
| `FiltersJson` / `SummaryJson` / `RowsJson` | `string` | Serialized filters, operational + financial summaries, PII-free rows |
| `PdfBytes` / `PdfFileName` / `PdfGeneratedAtUtc` | `byte[]?` / `string?` / `DateTime?` | Cached generated PDF 1.4 binary |
