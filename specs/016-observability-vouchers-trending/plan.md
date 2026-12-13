# Implementation Plan: Observabilidad, Rate Limiting + Trending ZSET y Voucher QR Asíncrono (`Spec 016`)

**Branch**: `016-observability-vouchers-trending` | **Date**: 2026-12-12 | **Spec**: [spec.md](spec.md)

## Technical Context

- **Language / Runtime**: C# 13 / .NET 10 (`DMGoTravel.Domain`, `DMGoTravel.Application`, `DMGoTravel.Infrastructure`, `DMGoTravel.Api`) + React 19 / TypeScript / Vite (`frontend-peru-premium/`)
- **Primary Dependencies**: EF Core + Npgsql (PostgreSQL 16 en puerto local `5433`), `StackExchange.Redis` `2.8.24` (Redis 7), `RabbitMQ.Client` `7.1.2` (RabbitMQ 4), `System.Security.Cryptography.HMACSHA256` (BCL, cero paquetes NuGet nuevos)
- **Architectural Constraints (`.specify/memory/constitution.md` v1.2.0)**:
  - **Principio I**: `Domain` y `Application` mantienen **cero** referencias a `StackExchange.Redis` y `RabbitMQ.Client` (validado por `BT-14-A01`).
  - **Principio III (`RP06`)**: Redis almacena únicamente métricas/contadores efímeros (`ratelimit`, `trending`, caché descriptiva y `epochs`), **jamás** cupos, noches de hotel, estados de reserva/pago ni secretos. Cualquier fallo de Redis opera en *fail-open* (`0%` HTTP 5xx).
  - **Principio IV & VI**: Todos los consumidores de RabbitMQ (`voucher`, `reminder`) verifican estado actual en PostgreSQL y operan de forma idempotente; el modo por defecto `Memory` + `InProcess` funciona al 100% sin servicios externos.

## Architecture & Component Design

1. **Observabilidad Administrativa, Métricas de Caché y Replay DLQ**:
   - `CacheMetricsTracker` (singleton thread-safe con `Interlocked`) contabiliza `Hits`, `Misses`, `Writes`, `Fallbacks` e `Invalidations` tanto en `RedisPublicReadCache` como en `MemoryPublicReadCache`.
   - Puerto `IInfrastructureObservabilityService` en `Application` implementado por `InfrastructureObservabilityService` en `Infrastructure`:
     - Mide latencia real (`Stopwatch`) contra PostgreSQL (`SELECT 1`), Redis (`PING` + lectura de `epochs`) y RabbitMQ (`QueueDeclarePassiveAsync` sobre las 5 colas primarias, `.retry` y `.dlq`).
     - `PurgePublicCacheAsync(scope)`: incrementa `epochs` en `O(1)` vía `ICacheInvalidator` y persiste `AuditLog` (`admin.infrastructure.cachePurge`).
     - `ReplayDeadLetterQueueAsync(queueKey, maxMessages)`: extrae mensajes de `{primaryQueue}.dlq` con `BasicGetAsync`, restablece `Attempt = 1`, republica al exchange `dmgo.events` con su `routingKey` primario, confirma `BasicAckAsync` y persiste `AuditLog` (`admin.infrastructure.dlqReplay`).
   - Endpoints en `AdminInfrastructureEndpoints.cs` bajo `/api/v1/admin/infrastructure`.

2. **Rate Limiting Distribuido y Ranking "En Tendencia" (`ZSET`)**:
   - Puerto `IDistributedRateLimiter` + `RateLimitingOptions` (`Enabled`, `WindowSeconds`, límites por política `auth.login`, `auth.register`, `auth.forgot_password`, `reservations.create`).
   - Implementación `DistributedRateLimiter` en `Infrastructure/Persistence/Caching/`: usa `StringIncrementAsync` + `KeyExpireAsync` en Redis con ventana fija/deslizante por época de tiempo y *fallback* automático en `IMemoryCache` / *fail-open* si Redis supera `OperationTimeoutMs`.
   - Middleware `RateLimitingMiddleware` en `DMGoTravel.Api/Middlewares/` que emite HTTP `429` con `ProblemDetails` (`code = "rate_limit_exceeded"`) y cabecera `Retry-After`.
   - Puerto `ITrendingTracker` implementado por `RedisTrendingTracker` (`SortedSetIncrementAsync` / `SortedSetRangeByRankWithScoresAsync` sobre `{prefix}trending:offers` y `{prefix}trending:hotels` con TTL de 7 días) y `MemoryTrendingTracker` (`ConcurrentDictionary`).
   - Integrado de forma no bloqueante en `GetCatalogOfferQueryHandler` (`+1`), `GetPublicHotelQueryHandler` (`+1`), `CreateReservationCommandHandler` (`+3`) y expuesto en `GET /api/v1/catalog/trending`.

3. **Voucher Oficial PDF con QR Firmado (HMAC-SHA256) y Recordatorio 10-Min vía RabbitMQ**:
   - Puerto `IVoucherSignatureService`: genera y verifica códigos compactos `DMGO-V1.{ReservationNumber}.{PublicIdCompact}.{IssuedUnix}.{HmacHex16}` firmados con `HMACSHA256` (comparación `CryptographicOperations.FixedTimeEquals`).
   - `QrCodeMatrixEncoder.cs` + `VoucherPdfBuilder.cs` en `Application/Features/Reservations/Voucher/`: codificador QR Byte-Mode (ISO/IEC 18004, ECC Level M, versiones 1–6) que dibuja los módulos oscuros como rectángulos vectoriales PDF (`x y w h re f`) junto al detalle completo del `OfferSnapshot` y `LodgingSnapshot` en hora oficial de Perú (`UTC-5`).
   - Topología RabbitMQ ampliada:
     - `dmgo.documents.voucher` (`voucher.generation.requested`): `RabbitMqVoucherConsumer` pre-genera y cachea el descriptor del voucher firmado tras `StartPaymentCommand` / `ProcessCulqiWebhookCommand`.
     - `dmgo.reservations.reminder.delay` (TTL `ReminderDelayTtlMs`, default `600_000` ms) → dead-letter a `dmgo.events` (`reservation.reminder.due`) → `dmgo.reservations.reminder`: `RabbitMqReservationReminderConsumer` verifica en PostgreSQL si la reserva sigue `Pending` sin pago aprobado y despacha `NotifyReservationPaymentReminderAsync` (`template: "reservation.payment_reminder"`, idempotencyKey `res-reminder-{PublicId:N}`).
   - Endpoints:
     - `GET /api/v1/reservations/{id:guid}/voucher`
     - `GET /api/v1/reservations/{id:guid}/voucher.pdf`
     - `GET /api/v1/vouchers/verify?code=...` (`AllowAnonymous`, PII enmascarado).

4. **Frontend `frontend-peru-premium`**:
   - Nueva página `/admin/infraestructura` (`AdminInfrastructurePage.tsx`) registrada en `AdminShell.tsx` y `App.tsx`.
   - Hook `useTrendingCatalog` + insignia **"En Tendencia"** en `ExperienceCard` y `HotelEditorialCard` (`HomePage`, `ExperiencesCatalogPage`, `HotelsAndMobilityPages`).
   - `ReservationTravelVoucher` conectado a `GET /api/v1/reservations/{id}/voucher` (QR firmado por backend + sello criptográfico) y descarga binaria real desde `GET /api/v1/reservations/{id}/voucher.pdf` con fallback offline en modo demo.
