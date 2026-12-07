# Quickstart Validation: Movilidad Informativa

## Automated Verification Commands

```powershell
# Domain unit tests
dotnet test tests/DMGoTravel.Domain.Tests/DMGoTravel.Domain.Tests.csproj --filter "FullyQualifiedName~CatalogMobilityDomainTests"

# Integration tests (create inactive, activation checks, unique active name, image failure preservation, audit)
dotnet test tests/DMGoTravel.Api.IntegrationTests/DMGoTravel.Api.IntegrationTests.csproj --filter "FullyQualifiedName~AdminCatalogAndMobilityTests"

# Load validation (includes /api/v1/mobility)
k6 run tests/k6/load-2000vu.js
```

## Expected Outcomes

- Public `GET /api/v1/mobility` returns only active categories in alphabetical order.
- Activating without image, capacity `<= 0`, missing description, or duplicate active name fails with `409`/`400`.
- Landing hides the «Movilidad» section and nav link when 0 active categories exist.
