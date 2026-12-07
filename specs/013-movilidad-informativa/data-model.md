# Data Model: Movilidad Informativa

Source of truth: `src/DMGoTravel.Domain/Modules/Mobility/MobilityItem.cs` and `src/DMGoTravel.Infrastructure/Persistence/Configurations/MobilityConfiguration.cs`.

## Entity: `MobilityItem`

| Field | Type | Constraints / Notes |
|---|---|---|
| `Id` / `PublicId` | `long` / `Guid` | Internal PK + external UUID |
| `Name` / `NormalizedKey` | `string` | Unique among active items (case-insensitive, trimmed; `DEC-049`) |
| `Type` | `string` | Vehicle category/type (`DEC-046`) |
| `Description` | `string` | Main features (`DEC-039`, required to activate) |
| `Capacity` | `int` | Positive integer `> 0` required to activate (`DEC-049`) |
| `IsActive` | `bool` | Defaults `false` on creation (`DEC-047`) |
| `ImagePublicId` / `ImageUrl` / `ImageContentType` / `ImageSizeBytes` / `ImageVersion` | nullable metadata | Single main image (`JPG`/`PNG`/`WebP`, `≤ 5 MB`, no gallery; `DEC-048`) |
| `RowVersion` | `long` | Optimistic concurrency token (`If-Match`) |
