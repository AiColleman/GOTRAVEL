# Quickstart Validation: Multimedia

## Automated Verification Commands

```powershell
# Domain signature & asset tests
dotnet test tests/DMGoTravel.Domain.Tests/DMGoTravel.Domain.Tests.csproj --filter "FullyQualifiedName~Phase6DomainTests"

# Integration tests (magic bytes, 5 MB limit, draft vs published access, main-image replacement)
dotnet test tests/DMGoTravel.Api.IntegrationTests/DMGoTravel.Api.IntegrationTests.csproj --filter "FullyQualifiedName~Phase6IntegrationsTests|FullyQualifiedName~AdminCatalogAndMobilityTests"
```

## Expected Outcomes

- Spoofed or oversized (`> 5 MB`) images fail with `415`/`413` before writing to storage and preserve prior images.
- Unpublished draft assets return `404`/`403` on `/api/v1/media/{assetId}` and `200 OK` on `/api/v1/admin/media/{assetId}`.
- Published assets remain readable by link after consumer deactivation while staying hidden from public catalog listings.
