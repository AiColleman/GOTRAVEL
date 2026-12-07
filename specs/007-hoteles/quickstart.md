# Quickstart Validation: Hoteles y Alojamiento

## Automated Verification Commands

```powershell
# Domain unit tests
dotnet test tests/DMGoTravel.Domain.Tests/DMGoTravel.Domain.Tests.csproj --filter "FullyQualifiedName~HotelDomainTests"

# Integration tests (hotels CRUD, inventory protection, proposals, atomic composite holds)
dotnet test tests/DMGoTravel.Api.IntegrationTests/DMGoTravel.Api.IntegrationTests.csproj --filter "FullyQualifiedName~HotelAndLodgingReservationTests"
```

## Expected Outcomes

- Incomplete hotels fail activation; duplicate active hotel/room-type names return `409 Conflict`.
- Reducing night inventory below committed rooms returns `409 Conflict` (`inventory_conflict`).
- Multi-night composite booking holds and releases shared `RoomInventoryNight` stock atomically.
