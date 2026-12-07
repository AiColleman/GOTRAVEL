# Quickstart Validation: Identidad y Autenticación

## Automated Verification Commands

```powershell
# Domain identity tests
dotnet test tests/DMGoTravel.Domain.Tests/DMGoTravel.Domain.Tests.csproj --filter "FullyQualifiedName~UserProfileDomainTests"

# Integration tests (register, verify/resend, login, refresh rotation/reuse, recovery, RBAC)
dotnet test tests/DMGoTravel.Api.IntegrationTests/DMGoTravel.Api.IntegrationTests.csproj --filter "FullyQualifiedName~SliceEndToEndTests|FullyQualifiedName~RecoverySliceTests|FullyQualifiedName~ContractSliceTests"

# Frontend security & account E2E
cd frontend-peru-premium
npx playwright test e2e/account-and-security-flow.spec.ts
```

## Expected Outcomes

- Unverified clients can log in but are blocked from creating reservations (`email_not_verified`).
- Refresh token rotation invalidates prior token; reuse revokes the full token family.
- Password reset revokes all active sessions; logout revokes only the active session.
- `client` JWT calling `/api/v1/admin/*` returns `403 Forbidden` (`application/problem+json`).
