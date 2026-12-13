# Tasks: Observabilidad, Rate Limiting + Trending ZSET y Voucher QR Asíncrono (`Spec 016`)

**Input**: `specs/016-observability-vouchers-trending/spec.md` & `plan.md`

## Phase 1: Especificación y Diseño (`Spec 016`)
- [x] T001 Crear `spec.md`, `plan.md`, `tasks.md` en `specs/016-observability-vouchers-trending/` y actualizar `specs/README.md`

## Phase 2: Observabilidad Administrativa, Purga de Caché y Replay de DLQ (Backend)
- [x] T002 Crear `IInfrastructureObservabilityService` y DTOs en `src/DMGoTravel.Application/Common/Interfaces/IInfrastructureObservabilityService.cs` + acciones de auditoría en `IAuditWriter.cs`
- [x] T003 Instrumentar `CacheMetricsTracker` en `MemoryPublicReadCache`, `RedisPublicReadCache`, `MemoryCacheInvalidator` y `RedisCacheInvalidator`
- [x] T004 Implementar `InfrastructureObservabilityService` (latencias `ms`, métricas Redis/Memory, conteo pasivo de colas RabbitMQ, purga `O(1)` y replay desde `.dlq` con `AuditLog`)
- [x] T005 Exponer `AdminInfrastructureEndpoints.cs` (`/api/v1/admin/infrastructure/overview`, `/cache/purge`, `/queues/{queueKey}/replay-dlq`) y registrar en `Program.cs`

## Phase 3: Rate Limiting Distribuido y Ranking "En Tendencia" (`ZSET`) (Backend)
- [x] T006 Crear puertos `IDistributedRateLimiter` e `ITrendingTracker` en `DMGoTravel.Application/Common/Interfaces/`
- [x] T007 Implementar `DistributedRateLimiter` (Redis + `IMemoryCache` fallback + *fail-open*) y `RateLimitingMiddleware` (`429` RFC 7807 + `Retry-After`)
- [x] T008 Implementar `RedisTrendingTracker` (`ZINCRBY` / `ZREVRANGE`) y `MemoryTrendingTracker`, integrar en `GetCatalogOfferQuery`, `GetPublicHotelQuery`, `CreateReservationCommand` y exponer `GET /api/v1/catalog/trending`

## Phase 4: Voucher Turístico Oficial PDF + QR HMAC-SHA256 y Recordatorio 10-Min en RabbitMQ (Backend)
- [x] T009 Crear `IVoucherSignatureService` (implementado con `HMACSHA256` en Infrastructure), `QrCodeMatrixEncoder` y `VoucherPdfBuilder` (`%PDF-1.4` con QR vectorial)
- [x] T010 Crear handlers/queries `GetReservationVoucherQuery`, `GetReservationVoucherPdfQuery`, `VerifyVoucherCodeQuery` y endpoints `/api/v1/reservations/{id}/voucher`, `/voucher.pdf` y `/api/v1/vouchers/verify`
- [x] T011 Extender `RabbitMqTopology`, `MessagingOptions` y `ReservationEmailNotifier` con `dmgo.documents.voucher` (`RabbitMqVoucherConsumer`) y `dmgo.reservations.reminder.delay` -> `dmgo.reservations.reminder` (`RabbitMqReservationReminderConsumer`), conectados a creación y confirmación de reservas

## Phase 5: Integración Frontend React (`frontend-peru-premium`)
- [x] T012 Extender `src/types/api.ts` y `src/api/services.ts` con contratos de infraestructura, trending y vouchers
- [x] T013 Construir `src/pages/admin/AdminInfrastructurePage.tsx` y enlazarla en `AdminShell.tsx` (`/admin/infraestructura`) y `App.tsx`
- [x] T014 Integrar insignias **"En Tendencia"** (`useTrendingCatalog`, `ExperienceCard`, `HotelEditorialCard`) y descarga/QR firmado oficial en `ReservationTravelVoucher`

## Phase 6: Verificación Integral
- [x] T015 Añadir `Spec016IntegrationTests.cs`, `Spec016ArchitectureAndComponentsTests.cs` (xUnit) y `spec016.test.tsx` (Vitest), verificando compilación limpia y 100% de suites en verde
