# Feature Specification: Vencimiento Automático y Liberación de Disponibilidad

**Feature Branch**: `003-vencimiento`

**Created**: 2026-10-31

**Status**: Implemented

**Input**: Requisitos de sistema `RF21`, `RF22`, historia de usuario `HU-20`, reglas `RN-19`–`RN-22`, `RN-28`, y decisiones `DEC-020`, `DEC-028`, `DEC-029`, `DEC-034`, `DEC-133`, `DEC-134` (origen documental: `docs/01-analisis-de-sistema/` y `sdd/specs/003-vencimiento/spec.md` v0.1).

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Cancelación automática de reservas pendientes vencidas y liberación única (Priority: P2)

Como responsable de la operación (`HU-20`), quiero que el sistema cancele automáticamente las reservas en estado `pending` cuyo plazo de pago haya vencido (15 minutos sin pago iniciado o 20 minutos con pago iniciado sin validar) en un máximo de 60 segundos, liberando una sola vez los cupos turísticos y el inventario hotelero.

**Why this priority**: Evita retenciones indefinidas de cupos turísticos y habitaciones por reservas abandonadas sin afectar reservas confirmadas o con pago en verificación dentro de su tolerancia.

**Independent Test**: Crear una reserva `pending` simple y otra compuesta con plazo vencido, ejecutar el proceso de expiración y comprobar transición a `cancelled`, liberación única de cupos/noches en ≤60 segundos, acción auditada `reservation.auto_cancelled` e idempotencia al repetir.

**Acceptance Scenarios**:

1. **Given** una reserva `pending` sin pago iniciado al cumplirse los 15 minutos desde su creación, **When** el proceso automático detecta el vencimiento, **Then** transiciona la reserva a `cancelled`, libera una sola vez los cupos turísticos y el alojamiento opcional en un máximo de 60 segundos, y registra `reservation.auto_cancelled` con actor de sistema.
2. **Given** una reserva `pending` con un pago iniciado antes del minuto 15 aún en verificación, **When** transcurren entre 15 y 20 minutos, **Then** el proceso conserva los recursos retenidos; si se cumplen los 20 minutos sin validación exitosa, la cancela y libera una sola vez.
3. **Given** reservas en estado `confirmed`, `completed` o `cancelled`, **When** se ejecuta el proceso de vencimiento, **Then** ninguna es modificada ni sufre una segunda liberación de inventario.

---

### User Story 2 - Recuperación ante fallos y preservación de plazos históricos (Priority: P2)

Como administrador de operación (`DEC-029`, `DEC-133`), necesito que cualquier fallo durante el vencimiento reintente automáticamente conservando evidencia, alerte al administrador si persiste sin admitir nuevos pagos, y que los cambios de configuración de plazos solo afecten a reservas nuevas.

**Why this priority**: Garantiza resiliencia operativa (`AC02`) y evita que fallos transitorios dejen cupos bloqueados sin visibilidad.

**Independent Test**: Simular cambio de configuración de plazos con reservas previas existentes (conservan sus límites originales) y verificar reintentos/evidencia en auditoría sin crear estados `expired` o `processing`.

**Acceptance Scenarios**:

1. **Given** una reserva `pending` creada con un plazo configurado específico, **When** se modifica la configuración global de plazos, **Then** la reserva existente conserva exactamente sus fechas límite originales (`PaymentDeadlineAtUtc` y `ValidationDeadlineAtUtc`).
2. **Given** un fallo operativo durante la ejecución del vencimiento, **When** el trabajador reintenta, **Then** no duplica liberaciones ya completadas, conserva evidencia en auditoría y alerta al administrador si el fallo persiste mientras impide nuevos pagos o confirmaciones tardías.

---

### Edge Cases

- **Rechazo definitivo en tolerancia (minuto 18) (`DEC-027`)**: Se cancela y libera inmediatamente al recibirse el rechazo sin esperar al minuto 20.
- **Validación exacta en minuto 20 (`DEC-028`)**: No confirma la reserva; aplica vencimiento y deriva el cobro a devolución (`002-pagos`).
- **Sin estados nuevos (`DEC-020`)**: Nunca se crean estados `expired` ni `processing`; el estado final es siempre `cancelled`.
- **Demora operativa de 60s (`DEC-034`)**: Los 60 segundos máximos para ejecutar la liberación NO amplían la ventana de pago (15m) ni la tolerancia de validación (20m).
- **Pago tardío posterior al vencimiento (`DEC-001`)**: La reserva permanece `cancelled` y el pago se procesa como caso de devolución en `002-pagos`.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: System MUST automatically cancel `pending` reservations reaching their applicable exclusive deadline: 15 minutes without an initiated payment, or 20 minutes with an on-time payment still unvalidated (`RF21`, `HU-20`, `RN-20`, `DEC-020`, `DEC-028`).
- **FR-002**: System MUST process only `pending` reservations and MUST NOT modify `confirmed`, `completed`, or `cancelled` reservations (`HU-20`, `RN-20`).
- **FR-003**: System MUST release held tourist departure seats and optional hotel room nights atomically and idempotently exactly once per reservation (`RF22`, `RN-21`, `RN-22`).
- **FR-004**: System MUST target completion of automatic cancellation and hold release within 60 seconds after the applicable deadline without extending payment or validation cutoffs (`DEC-034`).
- **FR-005**: System MUST transition expired reservations exclusively to `cancelled` (never `expired` or `processing`), preserving historical amounts and snapshots (`RN-02`, `DEC-020`).
- **FR-006**: System MUST preserve each reservation's originally assigned deadlines when timeout configuration changes (`DEC-029`).
- **FR-007**: System MUST audit every automatic expiration under action `reservation.auto_cancelled` with system actor, reservation ID, timestamp, deadline, and result (`HU-20`, `RF23`, `RN-28`).
- **FR-008**: System MUST retry automatically on transient expiration failures without double-releasing holds and alert administrators on persistent failures while blocking late payments or confirmations (`DEC-133`).

### Key Entities

- **Reservation**: Holds `Status`, `PaymentDeadlineAtUtc`, `ValidationDeadlineAtUtc`, `CancellationOrigin.AutoExpiry`.
- **ReservationHold**: Tracks `State` (`held` → `released`) and `ReleasedAtUtc` for single-release idempotency.
- **AuditLog**: Records `reservation.auto_cancelled` and failure/retry telemetry.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: 100% of expired `pending` reservations transition to `cancelled` and commit hold release within ≤60 seconds of cutoff in normal operation (`DEC-034`).
- **SC-002**: Re-running expiration over already-expired reservations produces 0 duplicate releases and 0 state mutations (`RN-22`, `AC07`).
- **SC-003**: 100% of automatic cancellations produce a `reservation.auto_cancelled` audit entry (`HU-20`, `AC09`).
- **SC-004**: Expiration worker faults produce 0 disruption to unrelated HTTP API requests (`AC02`).

## Assumptions

- Deadlines are persisted in UTC and evaluated against server clock (`IDateTimeProvider`).
- Administrative alerts for persistent failures route through `004-notificaciones`.
- Late payment charges arriving after expiration are reconciled as refund cases in `002-pagos`.
