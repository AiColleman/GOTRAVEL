# Feature Specification: Reservas del Cliente (Simple y Compuesta)

**Feature Branch**: `001-reservas`

**Created**: 2026-10-22

**Status**: Implemented

**Input**: Requisitos de sistema `RF05`, `RF06`, `RF10`, `RF11`, `RF18`, `RF19`, `RF22` (cancelación), historias de usuario `HU-06`, `HU-07`, `HU-10`, `HU-11`, `HU-22`, reglas `RN-01`–`RN-14`, `RN-19`–`RN-25`, `RN-28`, y decisiones `DEC-001`–`DEC-037` (origen documental: `docs/01-analisis-de-sistema/` y `sdd/specs/001-reservas/spec.md` v0.13).

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Reservar servicio turístico simple con disponibilidad real (Priority: P1)

Como cliente autenticado con correo verificado (`HU-06`), quiero reservar un tour o paquete turístico predefinido para una salida específica y una cantidad positiva de personas, bloqueando temporalmente mis cupos sin riesgo de sobreventa.

**Why this priority**: Es el flujo comercial central que habilita la comercialización turística y protege la disponibilidad ante concurrencia.

**Independent Test**: Crear una reserva sobre una salida activa con cupos suficientes y validar que nace en estado `pending`, descuenta temporalmente los cupos y rechaza una segunda solicitud concurrente por el último cupo.

**Acceptance Scenarios**:

1. **Given** un cliente autenticado con correo verificado y una salida turística activa con cupos suficientes, **When** solicita crear una reserva para una cantidad positiva de personas sin alojamiento, **Then** el sistema crea la reserva en estado `pending`, bloquea temporalmente los cupos solicitados y fija la ventana de 15 minutos para iniciar el pago y 20 minutos para validación.
2. **Given** dos clientes solicitando simultáneamente el último cupo disponible de la misma salida, **When** ambas solicitudes compiten de forma concurrente, **Then** exactamente una solicitud obtiene el cupo y la otra recibe un rechazo de indisponibilidad sin generar sobreventa.
3. **Given** un cliente sin autenticar, con correo sin verificar, con oferta/salida inactiva o con cantidad de personas menor o igual a cero, **When** intenta crear una reserva, **Then** el sistema rechaza la operación sin bloquear recursos.

---

### User Story 2 - Agregar alojamiento opcional en reserva compuesta atómica (Priority: P1)

Como cliente autenticado (`HU-22`), quiero agregar opcionalmente una propuesta de alojamiento (una única habitación de un tipo de habitación y hotel asociados a la salida elegida, en período múltiplo de 24 horas) dentro de mi misma reserva turística, de modo que todo se valide y reserve de forma atómica.

**Why this priority**: Diferenciador clave de la agencia (venta combinada tour + hotel) con alto riesgo de inconsistencias parciales si no es indivisible.

**Independent Test**: Crear una reserva con propuesta hotelera válida y verificar que bloquea tanto los cupos turísticos como la noche/período hotelero en una sola transacción, y que un fallo hotelero revierte por completo el bloqueo turístico.

**Acceptance Scenarios**:

1. **Given** una salida turística con propuestas de alojamiento activas vinculadas en hora local de Perú (múltiplos completos de 24 horas), **When** el cliente selecciona una propuesta y un tipo de habitación activo disponible, **Then** el sistema bloquea en una única transacción atómica los cupos turísticos y una habitación por cada noche/período del rango, mostrando la capacidad de la habitación junto al total de viajeros.
2. **Given** una reserva compuesta donde falla la disponibilidad de la habitación en alguna noche del período, **When** se procesa la creación, **Then** el sistema revierte todo bloqueo turístico y hotelero, no persiste reserva parcial e informa la indisponibilidad para permitir elegir otra propuesta o continuar sin hotel por elección explícita del cliente.
3. **Given** una habitación con capacidad menor o mayor al total de viajeros del tour, **When** el cliente la selecciona para alojar total o parcialmente al grupo, **Then** el sistema permite la reserva manteniendo la tarifa fija del tipo de habitación y sin exigir que toda la comitiva se aloje en la única habitación.

---

### User Story 3 - Conocer el precio oficial e histórico antes de pagar (Priority: P1)

Como cliente (`HU-07`), quiero ver el total oficial calculado por el sistema en soles peruanos (`PEN`) antes de pagar, con la seguridad de que mi precio y condiciones contratadas no cambiarán aunque el catálogo se actualice después.

**Why this priority**: Garantiza integridad financiera (`RS06`) y transparencia comercial antes de iniciar el cobro.

**Independent Test**: Enviar una solicitud de reserva manipulando precios desde el cliente, modificar luego las tarifas del catálogo y verificar que la reserva conserva el importe oficial original calculado en backend.

**Acceptance Scenarios**:

1. **Given** una salida con tarifa oficial vigente (rebajada si tiene descuento activo, o normal) y una propuesta hotelera opcional con tarifa por período de 24 horas, **When** se crea la reserva, **Then** el sistema calcula `Subtotal turístico + (Tarifa fija habitación × períodos de 24h)` en `PEN` con dos decimales, ignorando cualquier monto enviado por el cliente.
2. **Given** una reserva ya creada, **When** el administrador cambia precios, horarios del hotel o desactiva la oferta/hotel/salida posteriormente, **Then** la reserva conserva intactos sus importes históricos, horarios asignados y condiciones originales.

---

### User Story 4 - Consultar historial y detalle propio aislado (Priority: P1)

Como cliente autenticado (`HU-10`), quiero consultar únicamente mi historial paginado de reservas y el detalle de cada una, sin que otros clientes puedan acceder a mis datos ni yo a los ajenos.

**Why this priority**: Permite seguimiento del cliente y cumple aislamiento de privacidad (`AC05`, `RN-25`).

**Independent Test**: Consultar el historial con dos clientes distintos y comprobar paginación de 10 elementos, orden determinista, página vacía/inválida y rechazo `404` sin fuga de información ante IDs ajenos.

**Acceptance Scenarios**:

1. **Given** un cliente autenticado con reservas en múltiples estados (`pending`, `confirmed`, `completed`, `cancelled`), **When** consulta su historial, **Then** recibe hasta 10 reservas por página ordenadas por creación descendente (desempatadas por número único de reserva descendente), con estado, oferta, alojamiento opcional, cantidades e importes.
2. **Given** un cliente sin reservas o que solicita una página válida sin resultados, **When** consulta su historial, **Then** recibe lista vacía con el mensaje «No hay reservas en esta página» sin error ni redirección automática de página; si envía página `0`, negativa o texto, recibe error explícito «Número de página no válido».
3. **Given** un cliente autenticado que intenta consultar o cancelar el identificador de una reserva perteneciente a otro usuario, **When** ejecuta la petición, **Then** el sistema responde que el recurso no está disponible sin revelar su existencia ni sus datos.

---

### User Story 5 - Cancelar reserva propia pendiente con liberación única (Priority: P1)

Como cliente autenticado (`HU-11`), quiero cancelar una reserva mía en estado `pending` (sin pago en verificación) para liberar inmediatamente los cupos turísticos y el alojamiento bloqueado.

**Why this priority**: Evita retenciones innecesarias de inventario y ofrece control seguro al cliente antes del pago.

**Independent Test**: Cancelar una reserva propia `pending`, verificar liberación de cupos e inventario, repetir la cancelación verificando idempotencia (sin doble liberación) y comprobar rechazo cuando está `confirmed`, `completed` o en verificación de pago.

**Acceptance Scenarios**:

1. **Given** una reserva propia en estado `pending` sin pago en verificación, **When** el cliente solicita cancelarla, **Then** el sistema transiciona el estado a `cancelled`, libera una sola vez cupos turísticos y noches hoteleras, y registra la auditoría correspondiente.
2. **Given** una reserva ya en estado `cancelled`, **When** el mismo cliente repite la cancelación, **Then** el sistema informa que ya está cancelada sin ejecutar una segunda liberación de inventario.
3. **Given** una reserva con un pago actualmente en verificación, o en estado `confirmed` o `completed`, **When** el cliente solicita cancelarla directamente, **Then** el sistema rechaza la cancelación voluntaria.

---

### Edge Cases

- **Carrera cancelación vs inicio de pago (`DEC-033`)**: La primera operación registrada por el sistema gana; si la cancelación gana, se impide iniciar el pago; si el inicio de pago gana, la cancelación voluntaria queda bloqueada durante la verificación.
- **Cobro validado tras cancelación (`DEC-001`)**: La reserva permanece en `cancelled`, no reactiva cupos y deriva el cobro a caso de devolución gestionado en `002-pagos`.
- **Estancias hoteleras consecutivas (`DEC-030`)**: Una nueva reserva puede iniciar exactamente en el instante de salida de la anterior sin margen adicional de preparación, pero nunca solaparse.
- **Desactivación posterior de oferta/hotel/salida/propuesta (`DEC-026`, `DEC-032`)**: Impide nuevas reservas pero conserva las ya creadas (incluidas `pending`) con sus plazos originales.
- **Reducción de capacidad administrativa (`DEC-025`)**: Se rechaza reducir cupos o inventario por debajo de compromisos y retenciones vigentes.
- **Sin tolerancia de salida ni devolución por retiro anticipado (`DEC-010`, `DEC-019`)**: Las condiciones del alojamiento muestran ausencia de tolerancia post-salida y mantienen el importe contratado ante retiro anticipado.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: System MUST allow authenticated clients with verified email to create a `pending` reservation for a single active offer (`tour` or `package`) and active departure with sufficient seats (`RF05`, `RN-01`, `RN-04`–`RN-08`, `DEC-005`).
- **FR-002**: System MUST reject reservation creation for unauthenticated requests, unverified accounts, inactive/deleted offers or departures, or non-positive traveler counts (`RF05`, `RN-01`, `RN-05`, `RN-06`).
- **FR-003**: System MUST treat lodging as optional and, when selected, restrict it to a single room of one active room type from an active lodging proposal explicitly linked to the chosen departure, with duration as a positive integer multiple of 24 hours in Peru local time (`RF18`, `RN-09`–`RN-11`, `DEC-006`, `DEC-007`, `DEC-018`, `DEC-023`, `DEC-031`).
- **FR-004**: System MUST validate and hold tourist seats and optional room-night inventory atomically inside a single transaction, rolling back all holds on any failure and preventing overselling under concurrent requests (`RF18`, `RN-07`, `RN-12`, `RN-13`, `AC07`).
- **FR-005**: System MUST calculate tourist subtotal, optional lodging subtotal (`BaseRate × 24h periods`), and unified total exclusively in the backend in `PEN` with two decimal places, ignoring client-supplied amounts and persisting immutable historical snapshots (`RF06`, `RF19`, `RN-02`, `RN-03`, `DEC-004`, `DEC-008`, `DEC-012`, `DEC-018`).
- **FR-006**: System MUST expose room capacity alongside total travelers before confirmation, allowing partial group lodging without altering the fixed room rate (`DEC-006`, `DEC-008`, `DEC-021`).
- **FR-007**: System MUST assign immutable per-reservation payment deadlines at creation (15 minutes exclusive to initiate payment; 20 minutes exclusive total validation tolerance only when payment started on time), unaffected by subsequent global config changes (`DEC-020`, `DEC-028`, `DEC-029`).
- **FR-008**: System MUST return paginated own reservation history (10 items/page, all statuses, ordered by creation descending with unique reservation number descending as tie-breaker), handling empty pages with «No hay reservas en esta página» and invalid page inputs with «Número de página no válido» (`RF10`, `DEC-016`, `DEC-035`–`DEC-037`).
- **FR-009**: System MUST strictly isolate private reservation access by owner, returning resource-not-available without disclosing existence or data to other clients (`RF10`, `RF11`, `RN-25`, `DEC-014`, `DEC-022`).
- **FR-010**: System MUST allow clients to cancel only their own `pending` reservations when no payment is under verification, releasing tourist and lodging holds idempotently exactly once, and rejecting voluntary cancellation of `confirmed`, `completed`, or payment-verifying reservations (`RF11`, `RF22`, `RN-19`, `RN-21`, `RN-23`, `DEC-024`, `DEC-033`).
- **FR-011**: System MUST enforce `pending → confirmed` strictly via validated payment (`002-pagos`), keep `completed` terminal, and preserve `cancelled` if a late charge is confirmed (`RF08`, `RN-14`, `RN-23`, `DEC-001`).
- **FR-012**: System MUST audit reservation creation, voluntary cancellation, and automatic expiry with actor, action, entity, timestamp, and relevant changes (`RF23`, `RN-28`, `DEC-015`).

### Key Entities

- **Reservation**: Core aggregate representing a customer booking (`ReservationNumber`, owner `AccountId`, `OfferId`, `DepartureId`, `Status`, `PaymentDeadlineAtUtc`, `ValidationDeadlineAtUtc`, `TouristSubtotal`, `LodgingSubtotal`, `Total` in `PEN`, cancellation metadata).
- **ReservationOfferSnapshot**: Immutable historical capture of the booked offer type, name, departure window, traveler count, unit price per person, and tourist subtotal.
- **ReservationLodgingSnapshot**: Optional immutable historical capture of the booked lodging proposal, hotel name, room type name, room capacity, check-in/check-out dates, nights/periods, fixed rate, and lodging subtotal.
- **ReservationHold**: Traceable resource hold record (`departure` or `room_night`, `ResourceId`, `PeriodDate`, `Quantity`, `State`: `held`/`released`, `ReleasedAtUtc`) guaranteeing single-release idempotency.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: Concurrent requests competing for the final tourist seat or final hotel room yield 0 oversold seats and 0 negative inventory counts (`AC07`).
- **SC-002**: 100% of composite reservation failures leave 0 partially persisted reservations or orphaned resource holds (`RN-12`, `RN-13`).
- **SC-003**: 100% of client attempts to alter prices or access another user's reservation are rejected without exposing foreign booking data (`AC05`, `RS06`).
- **SC-004**: Repeated cancellation requests release held tourist seats and room nights strictly once (`RN-21`, `RF22`).
- **SC-005**: Standard reservation read/list operations maintain predictable paginated ordering and clear state distinction (`pending`, `confirmed`, `completed`, `cancelled`) (`AC01`, `AC10`).

## Assumptions

- Authentication, email verification, and `client` role enforcement are supplied by `005-identidad`.
- Active tours, packages, departures, and departure-level pricing are administered by `006-catalogo`.
- Active hotels, room types, shared night inventory, and departure-linked lodging proposals are administered by `007-hoteles`.
- Payment execution, webhook confirmation, and refunds are handled by `002-pagos`; automatic expiration within ≤60 seconds is executed by `003-vencimiento`.
- All dates are persisted in UTC and interpreted/displayed in Peru local time (`America/Lima`, UTC-5).
