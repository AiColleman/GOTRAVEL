# Feature Specification: Consulta y Operación Administrativa de Reservas

**Feature Branch**: `009-administracion-reservas`

**Created**: 2026-11-01

**Status**: Implemented

**Input**: Requisito de sistema `RF14`, historias de usuario `HU-16`, `HU-17` (P2), reglas `RN-14`, `RN-23`, `RN-24`, `RN-26`, `RN-28`, decisiones `DEC-149`–`DEC-154`, `DEC-170`, `DEC-172`, `DEC-178` (origen documental: `docs/01-analisis-de-sistema/` y `sdd/specs/009-administracion-reservas/spec.md` v0.2).

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Consultar y filtrar todas las reservas administrativas (Priority: P2)

Como administrador (`HU-16`), quiero consultar de forma paginada todas las reservas del sistema filtrando de manera combinada por estado, rango de fechas de creación (en hora Perú), cliente, identificador de reserva y oferta/hotel, y ver su detalle operativo completo sin datos sensibles de tarjeta.

**Why this priority**: Permite organizar la operación diaria de salidas y alojamientos con control total y trazabilidad.

**Independent Test**: Consultar `GET /api/v1/admin/reservations` y `GET /api/v1/admin/reservations/{id}` como `admin` combinando filtros (AND), orden descendente con desempate determinista y verificar rechazo `403` para rol `client`.

**Acceptance Scenarios**:

1. **Given** un administrador autenticado que consulta el listado de reservas, **When** aplica filtros combinados (estado, rango de fechas inclusivo en hora Perú, coincidencia parcial de correo de cliente activo, ID de reserva, oferta o hotel), **Then** recibe resultados paginados ordenados por creación descendente (desempatados por identificador único descendente) cumpliendo todos los filtros; una página válida vacía devuelve lista vacía sin error y una página inválida o rango invertido devuelve error explícito.
2. **Given** un administrador que consulta el detalle de una reserva, **When** abre el registro, **Then** ve reserva, cliente, oferta, fechas, viajeros, importes históricos, estado, pagos y devoluciones asociadas sin PAN/CVV ni datos sensibles de tarjeta.

---

### User Story 2 - Gestionar transiciones operativas válidas de reservas confirmadas (Priority: P2)

Como administrador (`HU-17`), quiero finalizar reservas confirmadas (`confirmed → completed`) una vez concluido el servicio y cancelar reservas confirmadas (`confirmed → cancelled`) estrictamente antes del inicio del servicio con motivo obligatorio, liberando recursos una sola vez y abriendo devolución total mediante `002-pagos` y aviso por `004-notificaciones`.

**Why this priority**: Garantiza que la operación administrativa cumpla las reglas estrictas del ciclo de vida sin permitir jamás confirmar manualmente una reserva `pending` sin pago validado (`RN-14`).

**Independent Test**: Ejecutar `POST /api/v1/admin/reservations/{id}/cancel` (antes del inicio, con motivo obligatorio, verificando liberación de cupos/noches + apertura de `RefundCase` + aviso + auditoría) y `POST /api/v1/admin/reservations/{id}/complete` (tras fin de todos los componentes, con confirmación expresa), y verificar rechazo en `pending`, `completed`, `cancelled` o fuera de ventana.

**Acceptance Scenarios**:

1. **Given** una reserva `confirmed` cuyo inicio de servicio (instante más temprano entre actividad turística y alojamiento) aún no ha llegado, **When** un administrador solicita cancelarla proporcionando un motivo no vacío, **Then** el sistema transiciona atómicamente a `cancelled`, libera una sola vez cupos turísticos y noches hoteleras, abre un `RefundCase` por el importe total confirmado (`002-pagos`), encola aviso al cliente (`004-notificaciones`) y registra la auditoría inmutable.
2. **Given** una reserva `confirmed` donde ya concluyeron todos los períodos contratados (actividad turística y alojamiento opcional), **When** el administrador confirma expresamente la finalización, **Then** transiciona a estado terminal `completed` sin alterar pagos ni generar devoluciones y registra auditoría.
3. **Given** un intento administrativo de confirmar o cancelar una reserva `pending`, cancelar una reserva cuyo servicio ya inició, o modificar una reserva `completed` o `cancelled`, **When** se ejecuta la petición, **Then** el sistema la rechaza sin efectos parciales.

---

### Edge Cases

- **Sin edición de datos históricos (`RF-23`)**: El administrador nunca puede modificar importes, fechas, oferta o viajeros históricos de una reserva desde este flujo.
- **Cancelación administrativa repetida (`RF-13`, `RF-30`)**: Idempotente; nunca duplica liberación de cupos/habitaciones, caso de devolución, aviso ni auditoría.
- **Fallo externo de correo o devolución posterior (`RF-18`, `RF-32`)**: No revierte la cancelación local aplicada ni la liberación de cupos; el caso de devolución queda abierto y `004-notificaciones` reintenta/alerta.
- **Baja lógica del cliente (`010-clientes-auditoria`)**: Las reservas históricas del cliente dado de baja permanecen accesibles por identificador sin exponer búsquedas por correo oculto.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: System MUST restrict all administrative reservation listing, detail, and transition endpoints strictly to `admin` role, denying `client` access with `403 Forbidden` (`RF14`, `HU-16`, `RN-26`, `RS03`).
- **FR-002**: System MUST return paginated administrative reservations ordered by creation descending (tie-broken by unique ID descending) with AND-combined filters by status, inclusive Peru-time creation date range, client email/ID, reservation ID, and tour/hotel, rejecting invalid pages and inverted ranges (`HU-16`, `DEC-154`, `DEC-170`).
- **FR-003**: System MUST expose only two administrative transitions on `confirmed` reservations — `confirmed → completed` (strictly after all contracted service periods end, requiring explicit confirmation) and `confirmed → cancelled` (strictly before earliest contracted component start, requiring non-empty reason) — prohibiting manual transitions on `pending`, `completed`, or `cancelled` (`RF14`, `HU-17`, `RN-14`, `RN-23`, `RN-24`, `DEC-149`–`DEC-153`, `DEC-170`).
- **FR-004**: System MUST execute valid `confirmed → cancelled` atomically by releasing held tourist/lodging resources once, opening a full-amount `RefundCase` (`002-pagos`, 1 Peru business-day SLA), enqueueing a customer notice (`004-notificaciones`), and writing fail-closed immutable audit (`DEC-150`, `DEC-152`, `DEC-170`).
- **FR-005**: System MUST never expose sensitive card details or permit editing historical amounts, dates, offers, or travelers (`RN-02`, `RN-18`).
- **FR-006**: System MUST audit every applied administrative transition with actor, previous/new status, reason, refund reference, timestamp, and outcome (`RN-28`, `RN-29`).

### Key Entities

- **Reservation**: Transitioned via `CompleteByAdmin(...)` and `CancelByAdmin(...)` with `CancellationOrigin.Admin` and mandatory `CancellationReason`.
- **RefundCase**: Automatically opened for full confirmed amount on valid admin cancellation (`002-pagos`).
- **ReservationHold**: Released atomically and idempotently once on valid admin cancellation.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: 0% of `pending` reservations can be confirmed or cancelled via admin endpoints (`RN-14`, `DEC-149`).
- **SC-002**: 100% of valid `confirmed → cancelled` operations atomically release holds once, open a full-amount `RefundCase`, queue customer notice, and write an immutable audit entry (`DEC-170`).
- **SC-003**: 100% of repeated transition calls produce 0 duplicate resource releases, refund cases, or notifications (`AC07`).

## Assumptions

- Refund execution against Culqi still requires explicit admin authorization via `002-pagos` (`/api/v1/admin/refund-cases/{id}/authorize`).
- Customer cancellation notices dispatch asynchronously via `004-notificaciones`.
