# Phase 0 Research: Hoteles y Alojamiento

## Technical Decisions

### 1. Shared Per-Night Inventory Ledger (`DEC-031`, `RN-11`)
- **Decision**: Persist `RoomInventoryNight` with composite key `(RoomTypeId, StayDate)`, `QuantityTotal`, `QuantityCommitted`, and `RowVersion`.
- **Rationale**: Allows multiple `LodgingProposal` records across different tour departures to draw from the exact same physical room pool per night, naturally supporting contiguous back-to-back stays (`DEC-030`) and rejecting reductions below `QuantityCommitted` (`DEC-025`).
- **Alternatives considered**: Duplicating room counts per departure proposal (causes overselling across overlapping departures; prohibited by `DEC-031`).

### 2. Official Allied Hotels Bootstrap
- **Decision**: Provide idempotent `DevelopmentDataSeeder.SeedOfficialHotelsCatalogAsync` (`Program.cs`) for baseline official hotels catalog using static frontend assets in production while allowing full admin edits thereafter.
- **Rationale**: Ensures public hotel exploration works out-of-the-box on fresh deployments without breaking admin overrides.
- **Alternatives considered**: Hardcoding hotel lists in frontend only (violates backend source-of-truth and booking integration).
