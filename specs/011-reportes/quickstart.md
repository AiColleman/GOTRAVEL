# Quickstart Validation: Indicadores y Reportes PDF

## Automated Verification Commands

```powershell
# Domain unit tests
dotnet test tests/DMGoTravel.Domain.Tests/DMGoTravel.Domain.Tests.csproj --filter "FullyQualifiedName~ReportsAndPendingAuditDomainTests"

# Integration tests (snapshot calculation, currency separation, PII-free PDF 1.4 download)
dotnet test tests/DMGoTravel.Api.IntegrationTests/DMGoTravel.Api.IntegrationTests.csproj --filter "FullyQualifiedName~AdminReportsAndAuditRecoveryTests"

# Admin console E2E
cd frontend-peru-premium
npx playwright test e2e/admin-full-console.spec.ts
```

## Expected Outcomes

- Report summary separates contracted historical amounts (`PEN`) from confirmed payments/refunds by currency.
- Downloaded PDF begins with `%PDF-1.4`, contains summary and reservation numbers, and contains 0 client names, emails, or phones.
