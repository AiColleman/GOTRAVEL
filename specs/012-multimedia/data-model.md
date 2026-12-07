# Data Model: Multimedia

Source of truth: `src/DMGoTravel.Domain/Modules/Catalog/MediaAsset.cs`.

## Entity: `MediaAsset`

| Field | Type | Notes |
|---|---|---|
| `Id` / `PublicId` | `long` / `Guid` | Internal PK + public UUID used in `/api/v1/media/{assetId}` |
| `ObjectKey` / `Url` | `string` | Storage key and public API read URL |
| `ContentType` | `string` | Validated `image/jpeg`, `image/png`, or `image/webp` |
| `FileSizeBytes` | `long` | Validated `> 0` and `<= 5,242,880` (5 MB inclusive) |
| `Role` | `string` | `"main"` or `"gallery"` |
| `Position` | `int` | Display order within gallery |
| `IsPublished` | `bool` | `false` for drafts; set `true` upon consumer publication (`DEC-194`) |
| `OfferId` / `HotelId` / `RoomTypeId` / `MobilityItemId` | `long?` | Exclusive owner FK linking asset to its consumer |
