# Quickstart Validation: Catálogo Turístico

## Automated Verification Commands

```powershell
# Domain unit tests
dotnet test tests/DMGoTravel.Domain.Tests/DMGoTravel.Domain.Tests.csproj --filter "FullyQualifiedName~CatalogMobilityDomainTests"

# Integration tests (public filters, admin CRUD, activation rules, cache invalidation)
dotnet test tests/DMGoTravel.Api.IntegrationTests/DMGoTravel.Api.IntegrationTests.csproj --filter "FullyQualifiedName~AdminCatalogAndMobilityTests|FullyQualifiedName~Sprint2QualityAttributeTests"

# Load validation (k6)
k6 run tests/k6/baseline-ac01.js
k6 run tests/k6/load-2000vu.js
```

## Expected Outcomes

- Anonymous catalog queries exclude inactive/zero-departure offers and enforce AND filters + inverted-range validation.
- Admin edits invalidate public catalog cache immediately and reject capacity/itinerary/schedule violations on booked departures.
- k6 baseline meets `p95 ≤ 300 ms` with `0.00%` 5xx errors.
