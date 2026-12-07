# Data Model: Catálogo Turístico

Source of truth: `src/DMGoTravel.Domain/Modules/Catalog/` and `src/DMGoTravel.Infrastructure/Persistence/Configurations/CatalogConfiguration.cs`.

## Entities

### `Offer` (`Offer.cs`)
- `Id` / `PublicId`, `Type` (`OfferType.Tour` | `OfferType.Package`), `Name`, `NormalizedKey` (unique among active offers of same type), `Description`, `DurationValue` (`int > 0`), `DurationUnit` (`DurationUnit.Hours` | `DurationUnit.Days`), `PriceNormal` (`Money > 0`), `PriceDiscounted` (`Money?`, `0 < PriceDiscounted < PriceNormal`), `Conditions`, `IsActive` (defaults `false`), `DeletedAtUtc`, `RowVersion`.

### `OfferItineraryDay` (`OfferItineraryDay.cs`)
- `Id`, `OfferId`, `DayNumber` (`int`), `Title`, `Activities`.

### `TourDeparture` (`TourDeparture.cs`)
- `Id` / `PublicId`, `OfferId`, `StartsAtUtc`, `EndsAtUtc`, `CapacityTotal`, `CapacityCommitted` (invariant `CapacityTotal >= CapacityCommitted`), `PriceNormal` (`Money?`, required for booking), `PriceDiscounted` (`Money?`), `IsActive`, `DeletedAtUtc`, `RowVersion`.
