# Quickstart Validation: Administración de Reservas

## Automated Verification Commands

```powershell
# Domain unit tests
dotnet test tests/DMGoTravel.Domain.Tests/DMGoTravel.Domain.Tests.csproj --filter "FullyQualifiedName~AdminReservationDomainTests"

# Integration tests (filters, pagination, cancel+refund+release, complete, guards)
dotnet test tests/DMGoTravel.Api.IntegrationTests/DMGoTravel.Api.IntegrationTests.csproj --filter "FullyQualifiedName~AdminReservationTests"

# Admin console E2E
cd frontend-peru-premium
npx playwright test e2e/admin-full-console.spec.ts
```

## Expected Outcomes

- Admin filtering combines all criteria with deterministic descending ordering.
- `confirmed → cancelled` before start releases holds once, creates `RefundCase`, and audits; attempts after start or on `pending` fail cleanly.
- `confirmed → completed` succeeds only after contracted service end with explicit confirmation.
