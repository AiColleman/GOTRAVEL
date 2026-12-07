# Quickstart Validation: Perfil y Baja Lógica

## Automated Verification Commands

```powershell
# Domain unit tests
dotnet test tests/DMGoTravel.Domain.Tests/DMGoTravel.Domain.Tests.csproj --filter "FullyQualifiedName~UserProfileDomainTests"

# Integration tests (profile update, email change + session revocation, closure blockers & logical deletion)
dotnet test tests/DMGoTravel.Api.IntegrationTests/DMGoTravel.Api.IntegrationTests.csproj --filter "FullyQualifiedName~ProfileSliceTests"

# Frontend E2E account flow
cd frontend-peru-premium
npx playwright test e2e/account-and-security-flow.spec.ts
```

## Expected Outcomes

- Updating name/phone preserves existing sessions and records audit entries.
- Confirming email change updates verified email, revokes all sessions, and queues dual security notifications.
- Account closure fails with `409` while active reservations/refunds exist and succeeds logically once clear, blocking re-login and anonymizing admin PII views.
