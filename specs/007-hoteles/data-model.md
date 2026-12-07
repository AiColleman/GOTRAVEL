# Data Model: Hoteles y Alojamiento

Source of truth: `src/DMGoTravel.Domain/Modules/Hotels/` and `src/DMGoTravel.Infrastructure/Persistence/Configurations/HotelsConfiguration.cs`.

## Entities

- **`Hotel`**: `Id`, `PublicId`, `Name`, `NormalizedKey` (unique active), `Description`, `IsActive` (default `false`), `DeletedAtUtc`, `RowVersion`.
- **`HotelService`**: `Id`, `HotelId`, `Position`, `Text` (free-text amenity list).
- **`RoomType`**: `Id`, `PublicId`, `HotelId`, `Name`, `NormalizedKey` (unique per hotel), `Capacity` (`int > 0`), `BaseRate` (`Money > 0`, `PEN`), `IsActive`, `DeletedAtUtc`.
- **`RoomInventoryNight`**: Composite key `(RoomTypeId, StayDate)`, `QuantityTotal` (`>= 0`), `QuantityCommitted` (`<= QuantityTotal`), `RowVersion`.
- **`LodgingProposal`**: `Id`, `PublicId`, `DepartureId`, `HotelId`, `CheckInDate` (`DateOnly`), `CheckOutDate` (`DateOnly > CheckInDate`), `IsActive`.
