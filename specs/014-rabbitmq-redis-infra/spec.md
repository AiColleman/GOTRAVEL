# Feature Specification: Sistema de Colas Asíncronas (RabbitMQ) y Caché Distribuida (Redis)

**Feature Branch**: `014-rabbitmq-redis-infra`

**Created**: 2026-12-06

**Status**: Implemented

**Input**: User description: "Implementar un sistema de colas con RabbitMQ y caché con Redis manteniendo intacta la lógica de negocio y el sistema actual DMGOTRAVEL (`001`–`013`)."

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Caché distribuida compartida para lecturas públicas descriptivas con invalidación inmediata (Priority: P1)

Como visitante o administrador de una plataforma con potencial despliegue multi-instancia (`AC01`, `AC03`, `RP06`), quiero que las lecturas públicas descriptivas del catálogo turístico (`006`), movilidad informativa (`013`) y vitrina pública de hoteles (`007`) se sirvan desde una caché distribuida compartida con invalidación inmediata ante cualquier cambio administrativo, sin cachear jamás cupos, inventario hotelero, reservas ni pagos.

**Why this priority**: Elimina la desincronización de caché en memoria entre réplicas del backend, mantiene baja latencia bajo picos de lectura y protege estrictamente la integridad transaccional de disponibilidad (`RP06`).

**Independent Test**: Consultar catálogos públicos dos veces verificando hit en caché distribuida, editar/activar/desactivar una oferta, hotel o categoría de movilidad desde administración comprobando invalidación inmediata compartida, y simular una caída de caché verificando respuesta exitosa vía base de datos (fail-open).

**Acceptance Scenarios**:

1. **Given** un catálogo público con ofertas, hoteles o movilidad activos y la caché distribuida habilitada, **When** múltiples visitantes o instancias consultan el listado público descriptivo, **Then** la primera consulta lee de la base de datos y almacena la proyección pública con TTL configurable, y las consultas posteriores responden desde la caché compartida devolviendo exactamente el mismo contrato HTTP.
2. **Given** datos públicos cacheados en la caché distribuida, **When** un administrador crea, modifica, activa, desactiva o actualiza precios/imágenes de una oferta, hotel o movilidad, **Then** la caché compartida correspondiente se invalida inmediatamente para todas las instancias del backend.
3. **Given** una consulta de detalle con disponibilidad de salida, propuestas de alojamiento por salida o creación/cancelación de reserva, **When** un cliente consulta o reserva cupos/habitaciones, **Then** el sistema siempre lee y bloquea disponibilidad directamente en la base de datos transaccional sin usar jamás la caché como fuente de verdad (`RP06`).
4. **Given** una indisponibilidad o timeout temporal del servicio de caché distribuida, **When** un visitante consulta el catálogo público o un administrador actualiza contenido, **Then** el sistema degrada en modo fail-open consultando directamente la base de datos sin devolver errores HTTP ni bloquear la operación (`AC02`).

---

### User Story 2 - Despacho asíncrono de notificaciones transaccionales mediante colas y Outbox (Priority: P1)

Como cliente u operador (`004`, `AC02`, `ADR-008`), quiero que los correos transaccionales (comprobantes de pago confirmado, avisos de reserva/cancelación/devolución, verificación de correo, recuperación de contraseña y alertas administrativas) se publiquen desde el Outbox transaccional hacia una cola asíncrona dedicada para entregarse casi en tiempo real, con reintentos controlados, tolerancia a mensajes duplicados y cola de mensajes muertos (DLQ) ante fallos persistentes.

**Why this priority**: Sustituye la demora de sondeo periódico por despacho casi inmediato, desacopla los picos de tráfico de correo del hilo HTTP y preserva cero pérdida de mensajes gracias al Outbox transaccional.

**Independent Test**: Confirmar una reserva o solicitar un envío transaccional con el broker activo, verificar persistencia previa en Outbox, publicación en cola de notificaciones, consumo idempotente (reenviar el mismo mensaje no genera doble correo), reintento ante fallo temporal y enrutamiento a DLQ + incidencia administrativa (`NotificationIncident`) tras agotar reintentos.

**Acceptance Scenarios**:

1. **Given** un pago confirmado, registro de cuenta, cambio de correo, devolución o cancelación administrativa, **When** la transacción principal persiste el registro de entrega pendiente en el Outbox, **Then** un publicador asíncrono envía un mensaje durable a la cola de notificaciones y un consumidor entrega el correo mediante el proveedor configurado sin bloquear la respuesta HTTP.
2. **Given** una entrega repetida del mismo mensaje por garantía *at-least-once* del broker, **When** el consumidor procesa el mensaje duplicado, **Then** verifica el estado persistido en la base de datos y descarta el duplicado sin enviar un segundo correo (`RN-16`).
3. **Given** fallos repetidos del proveedor de correo o un mensaje irrecuperable, **When** se agotan los reintentos con backoff configurados, **Then** el mensaje se dirige a la cola de mensajes muertos (DLQ), la reserva confirmada permanece intacta (`confirmed`) y se registra una incidencia administrativa con correo enmascarado (`004`).

---

### User Story 3 - Colas resilientes para recuperación de auditoría post-cobro y disparo de vencimientos (Priority: P2)

Como responsable de operación (`003`, `010`, `AC07`, `AC09`), quiero que la recuperación de registros de auditoría pendientes post-cobro y el procesamiento de vencimiento automático de reservas `pending` operen a través de colas dedicadas con consumidores idempotentes y DLQ, manteniendo intacto el plazo máximo de 60 segundos para liberación de cupos y cero liberaciones duplicadas.

**Why this priority**: Permite escalar consumidores de tareas en segundo plano en varias instancias sin duplicar liberaciones de cupos ni perder evidencia de auditoría financiera.

**Independent Test**: Encolar una recuperación de auditoría pendiente y una expiración de reserva vencida con múltiples consumidores o entregas duplicadas, verificando recuperación exitosa de auditoría, transición única `pending → cancelled` con `reservation.auto_cancelled` en `≤ 60 s` y cero dobles liberaciones.

**Acceptance Scenarios**:

1. **Given** una entrada de auditoría pendiente generada tras un cobro irreversible (`010`), **When** el evento se encola en la cola de recuperación de auditoría, **Then** el consumidor persiste el registro inmutable correspondiente y marca la entrada recuperada; si agota reintentos, la envía a DLQ y dispara la alerta administrativa.
2. **Given** una o más reservas `pending` cuyo plazo aplicable (15 min sin pago o 20 min con pago en verificación) ha vencido (`003`), **When** se publica el evento de procesamiento en la cola de vencimientos, **Then** el consumidor aplica la cancelación y liberación única dentro del presupuesto máximo de 60 segundos (`DEC-034`), auditando `reservation.auto_cancelled` sin modificar reservas `confirmed`, `completed` o `cancelled`.

---

### User Story 4 - Modo degradado transparente, observabilidad operativa y cero regresión funcional (Priority: P1)

Como equipo de ingeniería y operaciones (`AC02`, `AC11`), necesito que el sistema mantenga compatibilidad total con las 13 funcionalidades existentes (`001`–`013`), permita operar en modo local/pruebas sin broker ni caché externa (`InProcess` / fallback local) y exponga el estado de salud de base de datos, caché distribuida y broker de mensajes sin alterar ningún contrato de API existente.

**Why this priority**: Garantiza que el sistema actual y toda su suite automatizada sigan funcionando sin cambios en la lógica de negocio ni bloqueos en entornos donde no haya infraestructura externa activa.

**Independent Test**: Ejecutar la suite completa existente con caché local y mensajería `InProcess` (100% en verde sin cambios funcionales), y ejecutar la suite de infraestructura contra PostgreSQL + Redis + RabbitMQ verificando `/health`, reconexión y preservación de contratos OpenAPI 3.1.

**Acceptance Scenarios**:

1. **Given** un entorno donde el broker de mensajería y la caché distribuida están deshabilitados por configuración (ej. pruebas unitarias/integración base), **When** se ejecuta todo el sistema y sus pruebas automatizadas existentes, **Then** el 100% de los flujos de `001`–`013` opera exactamente igual usando almacenamiento local de respaldo y procesamiento en proceso.
2. **Given** una caída temporal del broker de mensajes en producción mientras PostgreSQL sigue activo, **When** ocurren operaciones de negocio (reservas, pagos, notificaciones), **Then** el Outbox transaccional en PostgreSQL conserva todas las entregas pendientes y las publica automáticamente al restablecerse la conexión del broker sin perder mensajes ni afectar las operaciones HTTP.
3. **Given** una consulta al endpoint de diagnóstico de salud (`/health`), **When** se inspecciona el estado operativo, **Then** el sistema informa de manera clara el estado general y el estado individual de base de datos, caché distribuida y mensajería manteniendo compatibilidad retroactiva con los campos existentes.

---

### Edge Cases

- **Caída simultánea de Redis y RabbitMQ**: Las reservas, pagos, consultas públicas y administración siguen operando normalmente sobre PostgreSQL; las notificaciones y auditorías pendientes permanecen duraderas en el Outbox hasta la reconexión.
- **Datos sensibles prohibidos en caché y colas (`RN-18`, `RS07`)**: Nunca se almacenan PAN, CVV, contraseñas, tokens JWT/refresh, enlaces de verificación/restablecimiento sin protección ni PII restringida en claves de caché ni en payloads de mensajes.
- **Mensajes malformados o *poison pills***: Un mensaje con esquema inválido o fallo no recuperable se rechaza sin bucle infinito (`nack` sin re-encolar) enviándose directamente a la DLQ con correlación trazable.
- **Invalidación concurrente con lectura (stampede/stale read)**: Las escrituras administrativas invalidan la caché después de confirmar el commit en PostgreSQL para evitar re-poblar la caché con datos obsoletos antes del commit.
- **Doble entrega de mensaje de expiración o notificación**: La idempotencia autoritativa reside siempre en las restricciones y estado transaccional de PostgreSQL, nunca solo en el broker.
- **Baja lógica o desactivación de contenido**: Una oferta, hotel o movilidad desactivada desaparece de las lecturas públicas cacheadas inmediatamente tras el commit.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: System MUST preserve 100% of existing business rules, domain invariants, state machines, monetary calculations, security policies, and HTTP/OpenAPI contracts across features `001`–`013` without modifying functional behavior.
- **FR-002**: System MUST serve descriptive public reads for Tours, Packages (`006`), informational Mobility (`013`), and public Hotel catalog showcase (`007`) through a distributed cache with configurable TTL and versioned/namespaced keys.
- **FR-003**: System MUST NEVER cache critical availability, departure seat counts, hotel room-night inventory, reservation states, payment attempts, refunds, user secrets, or audit records (`RP06`).
- **FR-004**: System MUST invalidate affected distributed cache entries across all backend instances immediately after PostgreSQL transaction commit whenever an administrator creates, edits, activates, deactivates, updates pricing, or modifies images of catalog offers, hotels, or mobility items.
- **FR-005**: System MUST fail open transparently to PostgreSQL (or local fallback cache when configured) whenever distributed cache is unreachable, disabled, or times out, without returning HTTP errors (`AC02`).
- **FR-006**: System MUST persist authoritative asynchronous intent inside PostgreSQL Transactional Outbox tables (`NotificationDelivery`, `PendingAuditEntry`, `Reservation`) prior to publishing events to the message broker, guaranteeing zero lost jobs upon broker outages.
- **FR-007**: System MUST publish asynchronous messages to durable broker exchanges/queues for: (a) transactional notification dispatch (`004`), (b) post-payment pending audit recovery (`010`), and (c) expired pending reservation processing triggers (`003`).
- **FR-008**: System MUST consume all queued messages idempotently against PostgreSQL state so at-least-once redeliveries produce zero duplicate emails, zero duplicate audit entries, and zero duplicate inventory releases (`RN-16`, `RN-22`).
- **FR-009**: System MUST configure bounded retries with backoff and dedicated Dead-Letter Queues (DLQ) for persistently failing or malformed messages, preserving correlation IDs and surfacing administrative operational incidents where applicable (`003`, `004`, `010`).
- **FR-010**: System MUST exclude sensitive payment card data, plaintext passwords, session tokens, and secrets from all distributed cache values and broker message payloads (`RN-18`, `RS02`, `RS07`).
- **FR-011**: System MUST support an explicit configuration switch allowing local/test environments to run with in-memory caching and in-process background workers without requiring running cache or broker services (`AC11`).
- **FR-012**: System MUST reconcile pending PostgreSQL Outbox rows automatically upon broker recovery so no queued work remains stranded after transient broker downtime.
- **FR-013**: System MUST keep all cache and messaging infrastructure adapters decoupled behind application ports so domain and application business layers have zero direct dependencies on Redis or RabbitMQ libraries (Constitution Principle I).
- **FR-014**: System MUST expose operational health visibility for PostgreSQL, distributed cache, and message broker while preserving backward compatibility of `GET /health`.
- **FR-015**: System MUST provide reproducible local container orchestration for PostgreSQL, Redis, and RabbitMQ (including management interface) and document the architectural evolution via formal ADRs (`ADR-018`, `ADR-019`).

### Key Entities

- **Cache Entry (Descriptive Public Projection)**: Serializable, non-sensitive public read projection (Tours/Packages list, Mobility cards, Hotel showcase) keyed by namespace/scope with configurable TTL and explicit invalidation triggers.
- **Outbox Message Envelope**: Standardized asynchronous message payload (`MessageId`, `EventType`, `CorrelationId`, `OccurredAtUtc`, `AttemptCount`, lightweight resource reference IDs — never secrets or full PII blobs).
- **Queue Topology Definition**: Logical binding of primary work queues, retry/backoff queues, and Dead-Letter Queues (`DLQ`) for Notifications, Pending Audit Recovery, and Reservation Expiry.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: 100% of existing automated backend and frontend tests (`120` xUnit cases, Vitest, and Playwright E2E) pass with zero functional regressions (`0` broken business rules across `001`–`013`).
- **SC-002**: Public catalog and mobility reads served via distributed cache achieve `p95 ≤ 150 ms` under baseline load and `0.00%` HTTP 5xx under simulated cache outage (fail-open verification) (`AC01`, `AC02`).
- **SC-003**: Administrative catalog/hotel/mobility mutations become visible across all backend instances within `≤ 1 second` after commit via distributed cache invalidation.
- **SC-004**: Queued transactional notifications begin dispatch within `≤ 2 seconds` of outbox commit under normal broker operation (down from up to 30 seconds under polling), with `0` duplicate emails under simulated message redelivery (`RN-16`).
- **SC-005**: Reservation expiration triggered via queue completes cancellation and single hold release within the existing `≤ 60 second` budget with `0` double releases under concurrent consumers (`DEC-034`, `AC07`).
- **SC-006**: 100% of persistently failing or malformed queue messages route cleanly to their corresponding Dead-Letter Queue with traceable correlation metadata and `0` infinite requeue loops.

## Assumptions

- The backend remains a single ASP.NET Core 10 Modular Monolith (no split into microservices); consumers run as hosted services inside the monolith process (and can scale horizontally by running multiple monolith replicas).
- PostgreSQL remains the sole transactional source of truth for bookings, seats, hotel room nights, payments, refunds, idempotency records, and audit logs (`RP01`, `RP02`, `RP06`).
- Redis and RabbitMQ connection credentials are provided exclusively via environment variables or ignored local configuration files (`RS02`).
- Cloud hosting providers for managed Redis (e.g., Amazon ElastiCache for Redis) and managed RabbitMQ (e.g., Amazon MQ for RabbitMQ) will use standard Redis and AMQP 0-9-1 protocols over TLS when enabled in AWS (`ADR-018`, `ADR-019`, `ADR-020`; AWS v1 runs in `Memory`/`InProcess` mode).
