# Quickstart Validation: RabbitMQ + Redis Infrastructure

## Prerequisites

- .NET 10 SDK (`dotnet --version`)
- Docker Desktop / Docker Compose (PostgreSQL 16 + Redis 7 + RabbitMQ 4)

## Step 1: Start Local Infrastructure Stack

```powershell
docker compose up -d postgres redis rabbitmq
docker compose ps
```

- PostgreSQL: `localhost:5433` (`dmgotravel_aws_dev` / contenedor `dmgotravel-aws-postgres`)
- Redis: `localhost:6379` (contenedor `dmgotravel-aws-redis`)
- RabbitMQ AMQP: `localhost:5672` | Management UI: `http://localhost:15672` (contenedor `dmgotravel-aws-rabbitmq`, credenciales de `.env.example`)

## Step 2: Run Regression Suite (Offline / Default `Memory` + `InProcess` Mode)

Proves zero regressions on all 120 existing xUnit tests without requiring live Redis/RabbitMQ:

```powershell
dotnet build DMGoTravel.slnx
dotnet test tests/DMGoTravel.Domain.Tests/DMGoTravel.Domain.Tests.csproj
dotnet test tests/DMGoTravel.ArchitectureTests/DMGoTravel.ArchitectureTests.csproj
dotnet test tests/DMGoTravel.Api.IntegrationTests/DMGoTravel.Api.IntegrationTests.csproj
```

## Step 3: Run Redis & RabbitMQ Integration Verification

```powershell
$env:Caching__Provider = "Redis"
$env:Redis__ConnectionString = "localhost:6379"
$env:Messaging__Provider = "RabbitMq"
$env:RabbitMq__ConnectionString = "amqp://dmgotravel_aws_rabbit:dmgotravel_aws_rabbit_2026@localhost:5672/"

dotnet test tests/DMGoTravel.Api.IntegrationTests/DMGoTravel.Api.IntegrationTests.csproj --filter "FullyQualifiedName~RedisCacheIntegrationTests|FullyQualifiedName~RabbitMqQueueIntegrationTests"
```

## Step 4: Live Smoke & Fail-Open Check

1. Call `GET http://localhost:5194/health` → verify `postgres`, `cache (Redis)`, and `messaging (RabbitMq)` all report `Healthy`.
2. Call `GET /api/v1/catalog/tours` twice → verify Redis keys `dmgo:aws:v1:catalog:*` created via `docker exec dmgotravel-aws-redis redis-cli KEYS "dmgo:aws:v1:*"`.
3. Update an offer as `admin` → verify `dmgo:v1:catalog:epoch` increments and public read immediately reflects the change.
4. Stop Redis (`docker compose stop redis`) and call `GET /api/v1/catalog/tours` → verify `200 OK` (fail-open) and `/health` reports `Degraded` without HTTP 500.
5. Inspect RabbitMQ Management UI (`http://localhost:15672`) → verify `dmgo.events`, `dmgo.retry`, `dmgo.dlx`, and primary + retry + DLQ queues exist and consume messages cleanly.

## Step 5: Performance Validation (k6)

```powershell
k6 run tests/k6/baseline-ac01.js
k6 run tests/k6/load-2000vu.js
```
