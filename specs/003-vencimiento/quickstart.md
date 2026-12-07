# Quickstart Validation: Vencimiento Automático

## Automated Verification Commands

```powershell
# Domain deadline rules (15m / 20m exclusive cuts)
dotnet test tests/DMGoTravel.Domain.Tests/DMGoTravel.Domain.Tests.csproj --filter "FullyQualifiedName~ReservationExpiryDomainTests"

# Integration tests against PostgreSQL 16 (single release, ≤60s SLA, audit)
dotnet test tests/DMGoTravel.Api.IntegrationTests/DMGoTravel.Api.IntegrationTests.csproj --filter "FullyQualifiedName~ReservationExpiryTests"
```

## Expected Outcomes

- `IsExpiredAt_ShouldRespect15And20MinuteDeadlines` and `ConfirmPayment_AtOrAfterValidationDeadline_ShouldThrow` pass.
- `Expiry_WithoutPayment_ShouldCancelReleaseOnceAndAuditSystemAction` verifies single release and `reservation.auto_cancelled` audit entry.
- `Expiry_Worker_ShouldCommitWithin60Seconds` verifies end-to-end hosted worker execution completes within ≤60 seconds.
