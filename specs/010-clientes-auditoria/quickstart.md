# Quickstart Validation: Clientes, Auditoría y Exportación CSV

## Automated Verification Commands

```powershell
# Domain tests
dotnet test tests/DMGoTravel.Domain.Tests/DMGoTravel.Domain.Tests.csproj --filter "FullyQualifiedName~ReportsAndPendingAuditDomainTests"

# Integration tests (clients, audit, CSV exports, formula neutralization, pending audit recovery)
dotnet test tests/DMGoTravel.Api.IntegrationTests/DMGoTravel.Api.IntegrationTests.csproj --filter "FullyQualifiedName~AdminClientTests|FullyQualifiedName~AdminAuditTests|FullyQualifiedName~AuditSliceTests|FullyQualifiedName~AdminClientExportTests|FullyQualifiedName~AdminAuditExportTests|FullyQualifiedName~AdminReportsAndAuditRecoveryTests|FullyQualifiedName~ReservationPaymentAuditTests"
```

## Expected Outcomes

- Closed clients appear with ID, closed status, and reservation count only (0 PII leaked in list, detail, or CSV).
- CSV exports escape quotes/newlines and neutralize formula prefixes.
- Controllable mutations fail closed if audit fails; post-payment audit recovers via `PendingAuditRecoveryWorker`.
