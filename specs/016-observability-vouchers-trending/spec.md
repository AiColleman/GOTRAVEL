# Feature Specification: Observabilidad de Infraestructura, Rate Limiting + Trending ZSET y Voucher Turístico QR Asíncrono (`Spec 016`)

**Feature Branch**: `016-observability-vouchers-trending`  
**Created**: 2026-12-12  
**Status**: In Implementation  
**Depends On**: `001-reservas`, `002-pagos`, `004-notificaciones`, `006-catalogo`, `007-hoteles`, `010-clientes-auditoria`, `014-rabbitmq-redis-infra`

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Consola Administrativa de Observabilidad Viva, Purga de Caché y Replay de DLQ (Priority: P1)

Como administrador operativo de DMGOTRAVEL, necesito visualizar en tiempo real el estado y latencia (`ms`) de PostgreSQL, Redis y RabbitMQ, el *Cache Hit Ratio* y `epochs` vigentes, y la profundidad de cada cola y *Dead-Letter Queue* (`.dlq`), pudiendo invalidar la caché pública distribuida o reencolar mensajes desde `.dlq` con registro de auditoría.

**Independent Test**: Autenticado como administrador, consultar `GET /api/v1/admin/infrastructure/overview`, ejecutar `POST /api/v1/admin/infrastructure/cache/purge` verificando el incremento de `epoch` y auditoría, y ejecutar `POST /api/v1/admin/infrastructure/queues/{queueKey}/replay-dlq` verificando que los mensajes en `.dlq` vuelvan a procesarse.

**Acceptance Scenarios**:

1. **Given** un administrador autenticado, **When** consulta `GET /api/v1/admin/infrastructure/overview`, **Then** recibe salud y latencias (`ms`) de PostgreSQL, Redis/Memory y RabbitMQ/InProcess, contadores de caché (`hits`, `misses`, `hitRatioPercent`, `fallbacks`, `epochs`) y estado de las 5 tuberías de colas (`notifications`, `audit`, `expiry`, `vouchers`, `reminders`).
2. **Given** lecturas públicas cacheadas en `catalog`, `hotels` o `mobility`, **When** el administrador ejecuta `POST /api/v1/admin/infrastructure/cache/purge`, **Then** los `epochs` seleccionados se incrementan en `O(1)` y queda registrado un evento `admin.infrastructure.cachePurge` en `AuditLog`.
3. **Given** mensajes estacionados en una cola `.dlq` de RabbitMQ, **When** el administrador ejecuta `POST /api/v1/admin/infrastructure/queues/{queueKey}/replay-dlq`, **Then** hasta `maxMessages` mensajes se republicarán al exchange principal con `Attempt = 1`, se confirmarán (`ACK`) de la `.dlq` y quedará registrado `admin.infrastructure.dlqReplay` en `AuditLog`.

---

### User Story 2 - Rate Limiting Distribuido Anti-Bots y Ranking "En Tendencia" en Tiempo Real con Redis (Priority: P1)

Como plataforma comercial pública, necesito proteger los endpoints críticos de autenticación y creación de reservas contra ráfagas automatizadas mediante ventanas deslizantes/atómicas en Redis (con *fallback* en memoria y *fail-open* ante caída de Redis) y mostrar en tiempo real las experiencias y hoteles **En Tendencia** usando *Sorted Sets* (`ZSET`).

**Independent Test**: Superar el umbral configurado en `/api/v1/auth/login` o `POST /api/v1/reservations` y verificar respuesta `429 Too Many Requests` con `ProblemDetails` RFC 7807 (`code: "rate_limit_exceeded"`) y cabecera `Retry-After`; consultar detalles de ofertas/hoteles y verificar que `GET /api/v1/catalog/trending` devuelva el ranking ordenado por puntaje.

**Acceptance Scenarios**:

1. **Given** un cliente que excede la cuota por ventana en `/api/v1/auth/login`, `/api/v1/auth/register`, `/api/v1/auth/password/forgot` o `POST /api/v1/reservations`, **When** envía una solicitud adicional dentro de la ventana activa, **Then** recibe HTTP `429` con `application/problem+json` (`code = "rate_limit_exceeded"`) y cabecera `Retry-After`.
2. **Given** que Redis cae o no responde dentro de `OperationTimeoutMs`, **When** llega tráfico público o transaccional, **Then** el limitador degrada sin lanzar HTTP `5xx` (*fail-open* / memoria local).
3. **Given** visitas a `GET /api/v1/catalog/{type}/{id}` (`+1`), `GET /api/v1/hotels/{id}` (`+1`) y reservas creadas (`+3`), **When** el frontend consulta `GET /api/v1/catalog/trending`, **Then** obtiene los identificadores públicos y puntajes top de ofertas y hoteles sin almacenar jamás cupos ni estado financiero en Redis (`RP06`).

---

### User Story 3 - Voucher Oficial PDF con QR Firmado (HMAC-SHA256) y Recordatorio Pre-Expiración a los 10 Minutos vía RabbitMQ (Priority: P1)

Como viajero titular con reserva confirmada (y como guía en embarque), necesito descargar un **Voucher Turístico Oficial en PDF** con mis snapshots congelados en hora de Perú (`UTC-5`) y un **código QR firmado criptográficamente (HMAC-SHA256)** verificable sin exponer PII sensible; además, si mi reserva sigue pendiente al minuto 10 de los 15 minutos de bloqueo, debo recibir automáticamente un recordatorio de pago vía cola diferida TTL en RabbitMQ.

**Independent Test**: Confirmar una reserva y verificar la generación asíncrona por `dmgo.documents.voucher`, descargar `GET /api/v1/reservations/{id}/voucher.pdf` (`%PDF-1.4` válido con QR vectorial), verificar el código en `GET /api/v1/vouchers/verify?code=...` (y rechazo ante alteración de 1 carácter), y comprobar que una reserva `pending` dispara un único `NotificationDelivery` con `template = "reservation.payment_reminder"` al vencer el TTL de `dmgo.reservations.reminder.delay`.

**Acceptance Scenarios**:

1. **Given** una reserva que pasa a `Confirmed` (por pago directo o webhook Culqi), **When** se confirma la transacción en PostgreSQL, **Then** se publica `voucher.generation.requested` hacia `dmgo.documents.voucher` y el viajero puede obtener `GET /api/v1/reservations/{id}/voucher` y `GET /api/v1/reservations/{id}/voucher.pdf`.
2. **Given** un token QR `DMGO-V1...` emitido para una reserva confirmada, **When** un guía o sistema consulta `GET /api/v1/vouchers/verify?code=...`, **Then** valida la firma HMAC-SHA256 en tiempo constante y devuelve validez, número de orden, iniciales enmascaradas del titular, experiencia, fecha en `America/Lima` y estado actual en PostgreSQL; si el código fue alterado, devuelve `valid: false`.
3. **Given** una nueva reserva en estado `Pending` (ventana de 15 min), **When** vence el TTL de la cola diferida `dmgo.reservations.reminder.delay` (10 min por defecto, configurable en ms) y la reserva continúa `Pending` sin pago aprobado, **Then** `RabbitMqReservationReminderConsumer` genera idempotentemente una única notificación `reservation.payment_reminder`; si ya fue pagada o cancelada, descarta el mensaje sin enviar correo.

## Functional Requirements

- **FR-016-01**: Exponer `GET /api/v1/admin/infrastructure/overview`, `POST /api/v1/admin/infrastructure/cache/purge` y `POST /api/v1/admin/infrastructure/queues/{queueKey}/replay-dlq` protegidos exclusivamente para rol `admin` (`IAdminAccessGuard`).
- **FR-016-02**: Auditar toda purga manual de caché (`admin.infrastructure.cachePurge`) y todo replay de DLQ (`admin.infrastructure.dlqReplay`) en `AuditLog`.
- **FR-016-03**: Implementar middleware de Rate Limiting distribuido con contadores atómicos en Redis (`dmgo:aws:v1:ratelimit:{policy}:{subject}:{window}`), *fallback* en `IMemoryCache`, degradación *fail-open* y respuesta RFC 7807 `429` + `Retry-After`.
- **FR-016-04**: Implementar `ITrendingTracker` con Redis `ZSET` (`ZINCRBY` / `ZREVRANGE`) y equivalente en memoria para `Caching:Provider = "Memory"`, expuesto en `GET /api/v1/catalog/trending`.
- **FR-016-05**: Implementar firma y verificación HMAC-SHA256 (`IVoucherSignatureService`) y generador autónomo `%PDF-1.4` (`VoucherPdfBuilder`) con matriz QR ISO/IEC 18004 vectorial incrustada sin dependencias comerciales externas.
- **FR-016-06**: Extender `RabbitMqTopology` con `dmgo.documents.voucher` (`.retry`, `.dlq`) y `dmgo.reservations.reminder` + `dmgo.reservations.reminder.delay` (TTL configurable `ReminderDelayTtlMs`, default `600000` ms = 10 min).
- **FR-016-07**: Integrar en `frontend-peru-premium` la nueva vista administrativa `/admin/infraestructura`, las insignias **"En Tendencia"** en tarjetas de catálogo/hoteles y la descarga/verificación oficial del Voucher PDF + QR firmado en `Mi Cuenta` y `Checkout`.
