# Nivel 4 · Diagrama de código

> **Proyecto:** DMGOTRAVEL (`https://dmgotravell.lat`) · **Código real:** Solución `.NET 10` (`DMGoTravel.slnx`, `Specs 001`–`016`)  
> **Modelo:** C4 · Nivel 4 de 4 · **Notación:** UML de Clases por capas de Clean Architecture y Secuencia de Confirmación

---

## 1. Objetivo

Documentar la **organización real del código implementado** dentro de los componentes del [Nivel 3](Nivel3-Diagrama-de-Componentes.md): endpoints Minimal API, casos de uso CQRS (MediatR), puertos de `Application`, agregados/entidades de `Domain` y adaptadores concretos de `Infrastructure` (EF Core 10 sobre Amazon RDS PostgreSQL 16, `S3MediaStorage` sobre Amazon S3, Culqi, Resend, Google OAuth 2.0 y `BackgroundService`).

| Aspecto | Descripción |
|---|---|
| **Pregunta que responde** | ¿Qué clases, interfaces, agregados y adaptadores concretos componen cada módulo y cómo ejecutan el flujo crítico de confirmación de pago? |
| **Audiencia** | Desarrolladores y revisores técnicos. |
| **Notación** | UML de clases organizado en las **4 columnas de Clean Architecture** (`DMGoTravel.Api`, `DMGoTravel.Application`, `DMGoTravel.Domain`, `DMGoTravel.Infrastructure`) y UML de secuencia. |
| **Nivel anterior** | [`Nivel3-Diagrama-de-Componentes.md`](Nivel3-Diagrama-de-Componentes.md) |

---

## 2. Diagramas de clases por módulos (Clean Architecture)

Los cuatro diagramas siguientes agrupan la totalidad de módulos del backend manteniendo los puertos (`interface`) en `DMGoTravel.Application` y las implementaciones de persistencia, mensajería, caché y proveedores externos en `DMGoTravel.Infrastructure` (inversión de dependencias).

### 2.1 Vista 1 de 4 · Reservas, Vouchers QR y Pagos / Reembolsos

![Reservas, Vouchers y Pagos](../../img/01-reservas-pagos.png)

- **Reservations & Vouchers (`Specs 001, 003, 009, 016`):** `ReservationEndpoints` expone la creación de reservas y la emisión/verificación del voucher turístico oficial (`%PDF-1.4` con código QR vectorial firmado por `HmacVoucherSignatureService`). `CreateReservationCommandHandler` retiene cupos de tour y noches de hotel en una sola transacción ACID sobre `ApplicationDbContext`, congelando tarifas en `ReservationOfferSnapshot` y `ReservationLodgingSnapshot`. `ReservationExpiryWorker` libera reservas `Pending` vencidas en `≤ 60 s`.
- **Payments & Refunds (`Spec 002`):** `PaymentEndpoints` y `WebhookEndpoints` delegan en `StartPaymentCommandHandler` y `ProcessCulqiWebhookCommandHandler`. `HmacWebhookSignatureVerifier` valida la firma criptográfica antes de abrir bloqueos SQL, `ProcessedWebhookEvent` garantiza idempotencia estricta y `CulqiHttpPaymentGateway` / `CulqiHttpRefundGateway` aíslan el protocolo HTTP de Culqi.

### 2.2 Vista 2 de 4 · Identidad, Catálogo, Movilidad y Multimedia S3

![Identidad, Catálogo, Movilidad y Multimedia S3](../../img/02-identidad-catalogo.png)

- **Identity & Profile (`Specs 005, 008, 010`):** `AuthEndpoints` y `ProfileEndpoints` gestionan registro `client`, login local (`PasswordHasherService`), login federado con Google OAuth 2.0 + PKCE (`GoogleOAuthService`), emisión de JWT asimétricos **RS256** (`JwtTokenService` + `JwtKeyProvider` alimentado desde AWS Secrets Manager) y rotación de `RefreshToken` en cookies `HttpOnly SameSite=Lax` bajo `https://dmgotravell.lat`.
- **Catalog, Mobility & Media S3 (`Specs 006, 012, 013, 015, 016`):** `CatalogEndpoints`, `MobilityEndpoints` y `MediaEndpoints` sirven ofertas cacheadas (`CachedOfferRepository`, `CachedMobilityRepository`), el ranking **«En Tendencia»** (`ITrendingTracker`) y los activos multimedia validados por *magic bytes* (`≤ 5 MB`). En producción AWS, `S3MediaStorage` implementa `IMediaStorage` sobre `IAmazonS3` usando el rol IAM de la instancia EC2 sobre el bucket privado `dmgotravel-prod-media-*` (`media/*`).

### 2.3 Vista 3 de 4 · Hoteles Aliados (Inventario por Noche) y Notificaciones Outbox

![Hoteles Aliados y Notificaciones Transaccionales](../../img/03-hoteles-notificaciones.png)

- **Hotels (`Spec 007`):** `HotelEndpoints` administra `Hotel`, `RoomType`, `LodgingProposal` y el inventario explícito por fecha nocturna `RoomInventoryNight` (`DateOnly` + `RowVersion`), evitando sobreventa cuando múltiples viajeros reservan rangos `[checkIn, checkOut)` superpuestos.
- **Notifications (`Spec 004`):**Las intenciones de correo se guardan como `NotificationDelivery` dentro de la misma transacción del caso de uso (*Transactional Outbox*). `NotificationDispatchWorker` las envía fuera de la transacción SQL mediante `ResendHttpEmailSender` desde `notificaciones@dmgotravell.lat` (DKIM/SPF/DMARC), mientras `/api/v1/webhooks/resend` procesa eventos Svix (`email.delivered`, `email.bounced`, `email.complained`, `email.delivery_delayed`) abriendo `NotificationIncident` cuando corresponde.

### 2.4 Vista 4 de 4 · Reportes, Exportaciones CSV, Auditoría y Observabilidad

![Reportes, Exportaciones, Auditoría y Observabilidad](../../img/04-reportes-auditoria.png)

- **Reports & Exports (`Spec 011`):** `AdminReportEndpoints` y `AdminExportEndpoints` calculan indicadores sobre `ReportSnapshot` sin doble conteo por reintentos de pago y gestionan `ExportJob` CSV asíncronos depurados periódicamente por `ExportCleanupService`.
- **Audit & Observability (`Specs 010, 014, 016`):** `AuditWriter` escribe registros inmutables `AuditLog` (*append-only*) respaldados por `PendingAuditEntry` y `PendingAuditRecoveryWorker`. `AdminInfrastructureEndpoints` e `InfrastructureObservabilityService` exponen telemetría en vivo de PostgreSQL, caché (`CacheMetricsTracker`) y colas, además de `/health` para el ALB.

---

## 3. Resumen de clases e interfaces clave por capa

| Tipo / Clase real | Capa | Responsabilidad concreta |
|---|---|---|
| `*Endpoints.cs` (19 archivos) | `DMGoTravel.Api` | Definición de rutas Minimal API (`/api/v1/*`, `/health`), validación HTTP, cabeceras `Idempotency-Key` y despacho a `IMediator`. |
| `RateLimitingMiddleware` | `DMGoTravel.Api` | Protección por IP y ruta con respuestas `429` RFC 7807 + `Retry-After` apoyada en `IDistributedRateLimiter`. |
| `IUnitOfWork` / `ApplicationDbContext` | `Application` / `Infrastructure` | Unidad de trabajo transaccional EF Core 10 + Npgsql 10 hacia Amazon RDS PostgreSQL `16.16` con TLS obligatorio. |
| `Reservation`, `ReservationOfferSnapshot`, `ReservationLodgingSnapshot`, `ReservationHold` | `DMGoTravel.Domain` | Agregado raíz de reserva, *snapshots* financieros inmutables y retenciones atómicas de cupos turísticos y noches de habitación. |
| `ExternalPayment`, `PaymentAttempt`, `ProcessedWebhookEvent`, `RefundCase` | `DMGoTravel.Domain` | Trazabilidad completa de cobros en `PEN`, deduplicación persistente de webhooks y ciclo administrativo de reembolsos. |
| `IVoucherSignatureService` / `HmacVoucherSignatureService` + `VoucherPdfBuilder` | `Application` / `Infrastructure` | Emisión nativa de vouchers PDF `%PDF-1.4` con código QR vectorial firmado con `HMAC-SHA256` (`Spec 016`). |
| `IMediaStorage` / `S3MediaStorage` & `LocalSandboxMediaStorage` | `Application` / `Infrastructure` | Puerto y adaptadores de almacenamiento multimedia; conmutación por `Media:Provider = S3 | Local` (`ADR-020`). |
| `CulqiHttpPaymentGateway`, `CulqiHttpRefundGateway`, `HmacWebhookSignatureVerifier` | `DMGoTravel.Infrastructure` | Adaptadores HTTP para cargos/reembolsos en Culqi y verificación criptográfica de firmas Culqi y Svix (Resend). |
| `JwtKeyProvider`, `JwtTokenService`, `GoogleOAuthService`, `PasswordHasherService` | `DMGoTravel.Infrastructure` | Criptografía RSA-2048 (`RS256`), intercambio OAuth 2.0 PKCE con Google y hashing seguro de contraseñas. |
| `ResendHttpEmailSender`, `NotificationDispatchWorker`, `OutboxRelayWorker` | `DMGoTravel.Infrastructure` | Adaptador HTTP de Resend y workers `BackgroundService` de entrega asíncrona resiliente (`InProcess` / RabbitMQ). |
| `IPublicReadCache`, `ITrendingTracker`, `IInfrastructureObservabilityService` | `Application` / `Infrastructure` | Puertos y adaptadores duales `Memory*` / `Redis*` para caché pública, ranking `ZSET` y observabilidad administrativa. |

---

## 4. Diagrama de secuencia: confirmar una reserva mediante pago validado

![Secuencia de confirmación de reserva por pago](../../img/nivel4-secuencia-confirmacion.png)

**Precondición:** La reserva existe en estado `Pending` con cupos de `TourDeparture` y noches de `RoomInventoryNight` retenidos transaccionalmente y con `ExternalPayment` + `PaymentAttempt` registrados.

| Paso | Interacción | Comportamiento implementado |
|---|---|---|
| **1–2** | `Culqi → CloudFront/ALB → WebhookEndpoints → MediatR` | Culqi invoca `POST https://dmgotravell.lat/api/v1/webhooks/culqi` con el cuerpo crudo y firma HMAC; el endpoint despacha `ProcessCulqiWebhookCommand`. |
| **3** | `Handler → HmacWebhookSignatureVerifier` | Verifica autenticidad en tiempo constante antes de abrir bloqueos en base de datos; si falla, responde `401 ProblemDetails`. |
| **4** | `Handler → ApplicationDbContext (RDS)` | Inicia transacción local y consulta `ProcessedWebhookEvent` por `(provider='culqi', eventId)`. |
| **5–6** | `Handler → ExternalPayment & Reservation` | Si el evento es nuevo, la reserva sigue `Pending` y el importe en `PEN` coincide, marca el pago exitoso, pasa la reserva a `Confirmed` y consolida las retenciones protegidas con `RowVersion`. |
| **7–8** | `Handler → Outbox + Audit + COMMIT` | Inserta `ProcessedWebhookEvent`, encola `NotificationDelivery` (confirmación + enlace al Voucher PDF+QR) y escribe `AuditLog` en **un único `SaveChangesAsync()`**. |
| **9–10** | `Handler → OutboxWakeupSignal / Culqi` | Despierta en memoria al worker local tras el commit y responde `200 OK` (`WebhookAckDto`) a Culqi. |
| **11–12** | `NotificationDispatchWorker → Resend` | Fuera de la transacción SQL, lee la entrega `pending` y envía el correo desde `notificaciones@dmgotravell.lat`; cualquier fallo de red reintenta con *backoff* sin revertir jamás el pago confirmado. |
| **A1 / A2** | *Ramas alternativas* | **A1 (Duplicado):** retorna `Duplicate = true` (`200 OK`) sin repetir efectos. **A2 (Pago tardío sobre reserva vencida/cancelada):** registra evidencia y auditoría para conciliación/reembolso administrativo sin sobrevender inventario ya liberado. |

---

## 5. Patrones de diseño y principios SOLID verificables en el código

| Patrón / Principio | Materialización en `DMGoTravel.slnx` |
|---|---|
| **Ports & Adapters (Hexagonal / Clean Architecture)** | `IMediaStorage` → `S3MediaStorage`, `IPaymentGateway` → `CulqiHttpPaymentGateway`, `IEmailSender` → `ResendHttpEmailSender`, `IGoogleOAuthService` → `GoogleOAuthService`. |
| **CQRS + Mediator** | Separación estricta de Commands mutadores y Queries de lectura despachados por MediatR con validadores FluentValidation. |
| **Repository + Unit of Work + Optimistic Concurrency** | Repositorios por agregado coordinados sobre un único `IUnitOfWork` (`ApplicationDbContext`) y tokens `RowVersion` en PostgreSQL 16. |
| **Transactional Outbox + Idempotent Consumer** | `NotificationDelivery`, `PendingAuditEntry`, `IdempotencyStore` y `ProcessedWebhookEvent` garantizan consistencia eventual sin pérdida ni duplicación. |
| **Dependency Inversion (DIP) & Open/Closed (OCP)** | Conmutación declarativa entre `Local` ↔ `S3`, `Memory` ↔ `Redis` e `InProcess` ↔ `RabbitMq` en `DependencyInjection.cs` sin modificar una sola línea de `Domain` ni `Application`. |
