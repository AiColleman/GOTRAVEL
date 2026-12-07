# Quickstart Validation: Notificaciones y Comprobantes

## Automated Verification Commands

```powershell
# Domain unit tests
dotnet test tests/DMGoTravel.Domain.Tests/DMGoTravel.Domain.Tests.csproj --filter "FullyQualifiedName~Phase6DomainTests"

# Integration tests (Resend webhook Svix, masked incidents, single manual resend, outbox decoupling)
dotnet test tests/DMGoTravel.Api.IntegrationTests/DMGoTravel.Api.IntegrationTests.csproj --filter "FullyQualifiedName~Phase6IntegrationsTests"
```

## Expected Outcomes

- Valid payment confirmation enqueues receipt without blocking payment commit.
- Resend bounce webhook creates a `NotificationIncident` with masked email (`bo***@example.test`) while reservation remains `confirmed`.
- Admin manual resend executes once with `Idempotency-Key` and records an audit entry.
