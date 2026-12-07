# Quickstart Validation: Pagos Electrónicos Culqi y Devoluciones

## Automated Verification Commands

```powershell
# Domain unit tests
dotnet test tests/DMGoTravel.Domain.Tests/DMGoTravel.Domain.Tests.csproj --filter "FullyQualifiedName~Phase6DomainTests"

# Integration tests against PostgreSQL 16 (card/Yape, webhooks, rejections, precedence, refunds)
dotnet test tests/DMGoTravel.Api.IntegrationTests/DMGoTravel.Api.IntegrationTests.csproj --filter "FullyQualifiedName~Phase6IntegrationsTests|FullyQualifiedName~ReservationPaymentMethodsTests|FullyQualifiedName~ReservationPaymentPrecedenceTests|FullyQualifiedName~ReservationPaymentRejectionTests|FullyQualifiedName~ReservationPaymentAuditTests"

# Frontend checkout E2E
cd frontend-peru-premium
npx playwright test e2e/booking-and-checkout-flow.spec.ts
```

## Expected Outcomes

- Card and Yape payment flows confirm reservations only after validated Culqi outcome.
- Duplicate Culqi webhooks return `duplicate: true` with 0 duplicated confirmations or notifications.
- Observed, duplicate, and late payments create `RefundCase` records requiring `admin` authorization.
- Checkout countdown renders server-derived remaining time and displays «Plazo de pago vencido» at zero.
