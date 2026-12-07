# Quickstart Validation: Reservas del Cliente

## Prerequisites

- .NET 10 SDK (`dotnet --version`)
- PostgreSQL 16 running (`docker compose up -d db`)
- Node.js 22+ for frontend tests (`frontend-peru-premium/`)

## Automated Verification Commands

### 1. Domain & Architecture Tests (No DB required)
```powershell
dotnet test tests/DMGoTravel.Domain.Tests/DMGoTravel.Domain.Tests.csproj --filter "FullyQualifiedName~DomainSliceTests|FullyQualifiedName~MoneyTests|FullyQualifiedName~ReservationExpiryDomainTests"
dotnet test tests/DMGoTravel.ArchitectureTests/DMGoTravel.ArchitectureTests.csproj
```

### 2. Real PostgreSQL 16 Integration Tests
```powershell
dotnet test tests/DMGoTravel.Api.IntegrationTests/DMGoTravel.Api.IntegrationTests.csproj --filter "FullyQualifiedName~SliceEndToEndTests|FullyQualifiedName~HotelAndLodgingReservationTests|FullyQualifiedName~IdempotencySliceTests|FullyQualifiedName~ReservationPaymentPrecedenceTests|FullyQualifiedName~ReservationPaymentAuditTests|FullyQualifiedName~ContractSliceTests|FullyQualifiedName~Sprint2QualityAttributeTests"
```

### 3. Frontend & E2E Validation
```powershell
cd frontend-peru-premium
npm run typecheck
npm test
npx playwright test e2e/booking-and-checkout-flow.spec.ts
```

### 4. Concurrency & Load Validation (k6)
```powershell
k6 run tests/k6/reservations-ac01-ac07.js
```

## Expected Outcomes

- All domain, architecture, and PostgreSQL integration tests pass with 0 failures.
- Concurrent last-seat test returns `1 Created / 7 Conflict / 0 oversold`.
- Repeated cancellation with `Idempotency-Key` releases holds once and replays cleanly.
- Foreign client access to `/api/v1/reservations/{id}` returns `404 Not Found` (`application/problem+json`).
