# Nivel 3 · Diagrama de componentes

> **Proyecto:** DMGOTRAVEL (`https://dmgotravell.lat`) · **Contenedor detallado:** API DMGOTRAVEL  
> **Modelo:** C4 · Nivel 3 de 4 · **Arquitectura:** Monolito Modular en ASP.NET Core 10 con Clean Architecture (`Specs 001`–`016`)

---

## 1. Objetivo

Abrir el contenedor **API DMGOTRAVEL** del [Nivel 2](Nivel2-DiagramadeContenedores.md) y documentar sus **componentes internos reales implementados en la solución `DMGoTravel.slnx`**: la capa HTTP de Minimal APIs, los 9 módulos funcionales de negocio y los 4 componentes técnicos transversales, detallando sus responsabilidades, rutas reales en el repositorio y contratos de colaboración.

| Aspecto | Descripción |
|---|---|
| **Pregunta que responde** | ¿Cómo está estructurado internamente el monolito modular y cómo colaboran sus módulos sin acoplarse a infraestructura externa? |
| **Audiencia** | Arquitectos y desarrolladores del proyecto. |
| **Nivel anterior** | [`Nivel2-DiagramadeContenedores.md`](Nivel2-DiagramadeContenedores.md) |
| **Siguiente nivel** | [`Nivel4-DiagramadeCodigo.md`](Nivel4-DiagramadeCodigo.md) |

---

## 2. Diagrama

![Diagrama de componentes de la API DMGOTRAVEL](../../img/nivel3-diagrama-de-componentes.png)

Todos los componentes dentro del marco punteado **Contenedor: API DMGOTRAVEL** se compilan y despliegan como un único proceso ASP.NET Core 10 en Docker (`:8080`). Las llamadas entre módulos ocurren en memoria mediante contratos de `DMGoTravel.Application`, nunca por llamadas HTTP internas.

---

## 3. Catálogo de componentes implementados

### 3.1 Capa de entrada HTTP

| Componente | Responsabilidad | Funcionalidades principales | Ubicación real en el repositorio |
|---|---|---|---|
| **Capa HTTP · Minimal API Endpoints y Middlewares** | Puerta de entrada HTTP/JSON del monolito. | Agrupa **19 clases de endpoints Minimal API** bajo `/api/v1` y `/health`; aplica `ForwardedHeaders` (`ForwardLimit = 2` para CloudFront → ALB), `RateLimitingMiddleware` (`429` RFC 7807 + `Retry-After`), autenticación JWT RS256, políticas RBAC (`client` / `admin`), lectura de `Idempotency-Key`, manejo centralizado de excepciones en `ProblemDetails`, OpenAPI y despacho CQRS vía `IMediator`. | `src/DMGoTravel.Api/Endpoints/*Endpoints.cs`, `src/DMGoTravel.Api/Middleware/`, `src/DMGoTravel.Api/Program.cs` |

### 3.2 Módulos funcionales de negocio (9 módulos)

| Módulo | Specs | Responsabilidad de negocio | Ubicación real en el código |
|---|---|---|---|
| **Identity (& Profile)** | `005`, `008`, `010` | Registro público exclusivamente `client`, login con contraseña (`PBKDF2-SHA512`) y Google OAuth 2.0 (PKCE), emisión JWT RS256, rotación/revocación de `RefreshToken`, verificación de correo, recuperación de contraseña, autogestión de perfil, baja lógica con anonimización PII y consulta administrativa de clientes. | `Modules/Identity/` en `Domain`; `Features/Auth/`, `Features/Profile/` y `Features/Admin/Clients/` en `Application`; `Auth/` y `Repositories/` en `Infrastructure`. |
| **Catalog** | `006`, `016` | Gestión y consulta pública de ofertas turísticas (`Tour` y `Package`), días de itinerario, salidas programadas (`TourDeparture`), validación/retención de cupos, caché de lecturas públicas y ranking **«En Tendencia»**. | `Modules/Catalog/` en `Domain`; `Features/Catalog/` y `Features/Admin/Catalog/` en `Application`; `CachedOfferRepository` y `OfferRepository` en `Infrastructure`. |
| **Hotels** | `007` | Gestión y consulta de hoteles aliados, servicios, tipos de habitación (`RoomType`), propuestas de alojamiento (`LodgingProposal`) e inventario y tarifa explícita por noche (`RoomInventoryNight`). | `Modules/Hotels/` en `Domain`; `Features/Hotels/` y `Features/Admin/Hotels/` en `Application`; `HotelRepository` en `Infrastructure`. |
| **Mobility** | `013` | Catálogo informativo público y administración de unidades de transporte turístico (`MobilityItem`), capacidades, especificaciones y galería multimedia con caché de lectura. | `Modules/Mobility/` en `Domain`; `Features/Mobility/` en `Application`; `CachedMobilityRepository` y `MobilityRepository` en `Infrastructure`. |
| **Reservations & Vouchers** | `001`, `003`, `009`, `016` | Creación atómica de reservas simples o combinadas (tour + hotel), cálculo de totales en backend, congelamiento en *snapshots* históricos, ciclo `Pending → Confirmed → Completed` / `Cancelled`, vencimiento automático y emisión/verificación de **Voucher PDF (`%PDF-1.4`) con QR vectorial firmado (`HMAC-SHA256`)**. | `Modules/Reservations/` en `Domain`; `Features/Reservations/`, `Features/Vouchers/` y `Features/Admin/Reservations/` en `Application`; `ReservationRepository` y `HmacVoucherSignatureService` en `Infrastructure`. |
| **Payments & Refunds** | `002` | Inicio idempotente de pagos con Culqi, registro de intentos (`PaymentAttempt`), verificación criptográfica de webhooks, deduplicación en `ProcessedWebhookEvent`, transición de reserva a `Confirmed` y gestión administrativa de reembolsos (`RefundCase`). | `Modules/Payments/` en `Domain`; `Features/Payments/` y `Features/Webhooks/` en `Application`; `Payments/` e `Integrations/CulqiHttpRefundGateway.cs` en `Infrastructure`. |
| **Notifications** | `004`, `016` | Registro transaccional de intenciones de correo (`NotificationDelivery`), envío vía Resend (`@dmgotravell.lat`), recepción de webhooks Svix (`delivered`, `bounced`, `complained`, `delivery_delayed`), apertura/resolución de incidentes (`NotificationIncident`) y reenvío administrativo. | `Modules/Notifications/` en `Domain`; `Features/Notifications/` y `Features/Webhooks/` en `Application`; `ResendHttpEmailSender` y `NotificationRepository` en `Infrastructure`. |
| **Reports & Exports** | `011` | Cálculo administrativo de KPIs e ingresos confirmados (sin doble conteo de reintentos), series temporales y generación/descarga asíncrona de exportaciones CSV (`ExportJob`) con control de capacidad concurrente (`503`). | `Modules/Reports/` y `Modules/Exports/` en `Domain`; `Features/Admin/Reports/` y `Features/Admin/Exports/` en `Application`; `Persistence/Exports/` y `ReportRepository` en `Infrastructure`. |
| **Audit** | `010` | Escritura *append-only* (`IAuditWriter`) de operaciones críticas sin secretos ni PII sensible, cola de contingencia (`PendingAuditEntry`) ante fallos transitorios y búsqueda administrativa paginada. | `Modules/Audit/` en `Domain`; `Features/Admin/Audit/` en `Application`; `AuditWriter`, `AuditRepository` y `PendingAuditRepository` en `Infrastructure`. |

### 3.3 Componentes técnicos transversales (4 componentes en `DMGoTravel.Infrastructure`)

| Componente técnico | Contratos en `Application` | Implementación en `Infrastructure` |
|---|---|---|
| **Workers & Transactional Outbox** | `IMessageBusPublisher` | `ReservationExpiryWorker`, `NotificationDispatchWorker`, `PendingAuditRecoveryWorker`, `OutboxRelayWorker`, `IdempotencyCleanupService` y `ExportCleanupService` (`InProcess` en AWS v1; consumidores `RabbitMq*Consumer` listos para `Messaging:Provider=RabbitMq`, `ADR-018`). |
| **Almacenamiento Multimedia** | `IMediaStorage` | `S3MediaStorage` sobre `IAmazonS3` (bucket privado `dmgotravel-prod-media-*`, prefijo `media/`, guardia de arranque `S3Media:BucketName`) en producción AWS (`ADR-020`), y `LocalSandboxMediaStorage` en desarrollo/CI sin credenciales AWS. |
| **Persistencia Transaccional** | `IUnitOfWork`, `IIdempotencyStore`, `I*Repository` | `ApplicationDbContext` (EF Core 10 + Npgsql 10), configuraciones fluidas por módulo, migraciones automáticas controladas, `IdempotencyStore` y concurrencia optimista mediante `RowVersion` (`xmin`). |
| **Caché, Rate Limit, Trending & Observabilidad** | `IPublicReadCache`, `ICacheInvalidator`, `IDistributedRateLimiter`, `ITrendingTracker`, `IInfrastructureObservabilityService` | Proveedores `Memory*` activos en AWS v1 y proveedores `Redis*` (`StackExchange.Redis`) listos por configuración (`ADR-019`); `InfrastructureHealthProbe` e `InfrastructureObservabilityService` alimentan `/health` y `/api/v1/admin/infrastructure/*`. |

---

## 4. Colaboración interna entre componentes

| Origen | Destino | Propósito | Mecanismo |
|---|---|---|---|
| **Minimal API Endpoints** | **Handlers de `Application`** | Traduce solicitudes HTTP en `Command` / `Query`, adjunta metadatos de correlación e idempotencia y devuelve DTOs o `ProblemDetails`. | `IMediator.Send(...)` en proceso |
| **CreateReservationCommandHandler** | **Catalog + Hotels + Audit** | Valida oferta/salida y cada noche `[checkIn, checkOut)`, retiene cupos y habitaciones, congela *snapshots* de precios y anexa auditoría en **un único commit**. | Repositorios compartiendo `ApplicationDbContext` + `IUnitOfWork` |
| **ProcessCulqiWebhookCommandHandler** | **Payments + Reservations + Notifications + Audit** | Verifica firma HMAC, deduplica `EventId`, confirma la reserva pendiente vigente, encola `NotificationDelivery` en el Outbox y escribe `AuditLog` atómicamente. | Transacción ACID local + `OutboxWakeupSignal` post-commit |
| **Catalog, Hotels y Mobility** | **Almacenamiento Multimedia** | Valida *magic bytes* (`JPEG`, `PNG`, `WebP` `≤ 5 MB`), registra `MediaAsset` y delega lectura/escritura binaria al puerto `IMediaStorage`. | Inyección de dependencias (`S3MediaStorage` en AWS) |
| **Workers (`BackgroundService`)** | **Reservations / Notifications / Audit / Exports** | Ejecuta cada ciclo en un `IServiceScope` propio: vence reservas `Pending` caducadas liberando inventario una sola vez, despacha correos por Resend, recupera auditoría pendiente y limpia llaves/exportaciones expiradas. | Sondeo periódico + señal en memoria `OutboxWakeupSignal` |

---

## 5. Reglas de arquitectura verificadas automáticamente

El proyecto protege las fronteras de este diagrama en cada ejecución de CI (`DMGOTRAVEL CI`) mediante `tests/DMGoTravel.ArchitectureTests/CleanArchitectureTests.cs`:

1. **`BT-01-A02`:** `DMGoTravel.Domain` no depende de `Application`, `Infrastructure` ni `Api`.
2. **`BT-01-A03`:** `DMGoTravel.Application` no depende de `Infrastructure` ni `Api`.
3. **`BT-01-A04`:** `DMGoTravel.Infrastructure` no depende de `Api`.
4. **`BT-14-A01`:** `Domain` y `Application` no referencian `StackExchange.Redis` ni `RabbitMQ.Client` (`ADR-018`, `ADR-019`).
5. **`BT-15-A01`:** `Domain` y `Application` no referencian ningún ensamblado `Amazon.*` del AWS SDK (`ADR-020`).
