# Feature Specification: Pagos Electrónicos Culqi, Confirmación y Devoluciones

**Feature Branch**: `002-pagos`

**Created**: 2026-11-01

**Status**: Implemented

**Input**: Requisitos de sistema `RF07`, `RF08`, historia de usuario `HU-08`, reglas `RN-14`–`RN-18`, `RN-24`, `RN-28`, y decisiones `DEC-001`, `DEC-002`, `DEC-012`, `DEC-013`, `DEC-017`, `DEC-020`, `DEC-024`, `DEC-027`, `DEC-028`, `DEC-033`, `DEC-120`–`DEC-132` (origen documental: `docs/01-analisis-de-sistema/` y `sdd/specs/002-pagos/spec.md` v0.7).

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Pagar reserva propia pendiente mediante Culqi (tarjeta o Yape) (Priority: P1)

Como cliente propietario (`HU-08`), quiero pagar el total oficial de mi reserva `pending` en un único cobro conjunto mediante Culqi (tarjeta o Yape) dentro de los 15 minutos iniciales, viendo el contador regresivo y la hora límite exacta, para confirmar mi viaje de forma segura.

**Why this priority**: Habilita el cobro electrónico oficial y la única transición autorizada `pending → confirmed`.

**Independent Test**: Iniciar un pago con tarjeta y otro con Yape sobre una reserva propia `pending`, verificar que se usa el monto almacenado en backend, que nunca se guardan PAN/CVV y que la reserva se confirma únicamente tras validar el resultado oficial de Culqi.

**Acceptance Scenarios**:

1. **Given** una reserva propia `pending` dentro de la ventana inicial (< 15 min) sin pago en verificación, **When** el cliente inicia el pago con tarjeta o Yape usando un token de Culqi, **Then** el sistema registra un intento (`PaymentAttempt`) por el importe histórico oficial en `PEN`, procesa el cargo ante Culqi y confirma la reserva (`confirmed`) únicamente al validar autenticidad, éxito, importe, moneda y referencia.
2. **Given** una reserva propia `pending` dentro de la ventana inicial, **When** el cliente visualiza el detalle o la pantalla de checkout, **Then** el sistema muestra el tiempo restante basado en la hora del servidor y la hora límite de los 15 minutos; al llegar a cero muestra literalmente «Plazo de pago vencido» y deshabilita iniciar nuevos pagos.
3. **Given** una solicitud de pago recibida exactamente a los 15 minutos o después, o sobre una reserva ajena, confirmada, completada o cancelada, **When** se intenta iniciar el pago, **Then** el sistema rechaza el inicio sin efectuar cargo.

---

### User Story 2 - Procesamiento idempotente de Webhooks, rechazos y verificación (Priority: P1)

Como sistema financiero (`HU-08`, `RN-15`, `RN-16`), necesito reconciliar de forma segura e idempotente los resultados síncronos y las notificaciones oficiales (webhooks) de Culqi, distinguiendo rechazos definitivos de resultados desconocidos («pago en verificación»).

**Why this priority**: Previene dobles confirmaciones, dobles notificaciones, cancelaciones prematuras y bloqueos falsos ante latencia externa.

**Independent Test**: Enviar un webhook Culqi autenticado dos veces y verificar que el segundo se marca como duplicado sin repetir efectos; simular un rechazo antes del minuto 15 (permite reintento), un rechazo durante la tolerancia 15–20 (cancela y libera de inmediato) y un resultado desconocido (bloquea reintento y cancelación voluntaria).

**Acceptance Scenarios**:

1. **Given** un webhook oficial de Culqi ya procesado previamente, **When** llega nuevamente el mismo evento externo, **Then** el sistema lo identifica como duplicado idempotente sin duplicar confirmación, registro de pago ni correo al cliente.
2. **Given** un intento rechazado por Culqi antes de concluir los 15 minutos iniciales, **When** se registra el rechazo, **Then** el sistema muestra el motivo comprensible (o «No se pudo procesar el pago» sin datos de tarjeta), mantiene la reserva `pending` y permite reintentar dentro de la ventana original sin reiniciarla.
3. **Given** un rechazo definitivo validado durante los 5 minutos de tolerancia (entre minuto 15 y 20), **When** se valida el rechazo, **Then** el sistema cancela la reserva en ese instante y libera sus recursos una sola vez sin esperar al minuto 20.
4. **Given** un resultado desconocido o timeout del proveedor, **When** el cliente consulta su reserva, **Then** el sistema muestra «pago en verificación», bloquea otro intento y bloquea la cancelación voluntaria hasta recibir resultado oficial o alcanzar el corte de 20 minutos.

---

### User Story 3 - Gestión de pagos tardíos, duplicados, observados y devoluciones administrativas (Priority: P2)

Como administrador (`DEC-001`, `DEC-017`, `DEC-120`–`DEC-128`), necesito que los cobros tardíos, duplicados o con discrepancia de importe/moneda abran automáticamente casos de devolución trazables (`RefundCase`) que yo autorizo explícitamente dentro de DMGOTRAVEL antes de ejecutarse con Culqi.

**Why this priority**: Garantiza recuperación financiera controlada ante carreras o anomalías sin reactivar inventario ni ejecutar reembolsos no autorizados.

**Independent Test**: Enviar un webhook de pago exitoso para una reserva ya cancelada, otro para una reserva ya confirmada y otro con importe distinto; verificar apertura de `RefundCase`, autorización administrativa explícita, ejecución en Culqi, reintento ante fallo e idempotencia al repetir.

**Acceptance Scenarios**:

1. **Given** un pago exitoso validado después de cancelarse la reserva (por vencimiento o cancelación voluntaria), **When** se procesa el evento, **Then** la reserva permanece `cancelled`, no se reactivan cupos y se abre un `RefundCase` por el importe total cobrado.
2. **Given** un segundo pago exitoso distinto sobre una reserva ya `confirmed`, **When** se valida el evento, **Then** la reserva sigue `confirmed` sin segunda notificación y se abre un `RefundCase` por el excedente completo.
3. **Given** un pago exitoso con importe o moneda distintos al total guardado, **When** se valida el evento, **Then** la reserva NO se confirma (se mantiene `pending` hasta minuto 20 bloqueando nuevos cobros y cancelación voluntaria), el pago se marca observado, se alerta al administrador y se habilita la devolución total.
4. **Given** un `RefundCase` abierto, **When** un administrador autenticado lo autoriza dentro del plazo de 1 día hábil (lunes a viernes hora Perú, excluyendo feriados), **Then** el sistema ejecuta la devolución vía Culqi, registra fecha, importe, referencia y observación, notifica al cliente que está en gestión y evita ejecuciones duplicadas; si falla, mantiene el caso abierto y permite reintento.

---

### Edge Cases

- **Validación exacta en el minuto 20 (`DEC-028`)**: Un pago validado exactamente al cumplirse los 20 minutos o después NO confirma la reserva; se aplica vencimiento y devolución.
- **Sin confirmación manual administrativa (`RN-14`)**: Ningún endpoint ni rol `admin` puede pasar una reserva `pending → confirmed` sustituyendo un pago validado.
- **Reintento de devolución fallida (`DEC-125`)**: Si Culqi devuelve error o resultado desconocido en la devolución, el caso sigue abierto, alerta al administrador y habilita reintento verificado sin doble reembolso.
- **Firma de webhook inválida (`RS08`)**: Todo webhook sin firma HMAC-SHA256 válida se rechaza sin alterar estados.
- **Medios fuera de alcance (`DEC-002`)**: PagoEfectivo y pagos parciales o divididos entre medios son rechazados.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: System MUST allow only the authenticated owner to start a single joint payment for their `pending` reservation strictly before the 15-minute payment deadline, using Culqi card or Yape exclusively (`RF07`, `HU-08`, `DEC-002`, `DEC-012`, `DEC-020`, `DEC-028`).
- **FR-002**: System MUST derive payment amount and currency (`PEN`) solely from the persisted reservation record, rejecting client-defined amounts and never storing PAN, CVV, or sensitive card data (`RF07`, `RN-03`, `RN-18`, `RS06`, `RS07`).
- **FR-003**: System MUST persist every payment attempt (`PaymentAttempt`) linked to its reservation with external provider references, amount, currency, timestamp, and outcome (`RF07`, `RN-17`).
- **FR-004**: System MUST transition `pending → confirmed` exclusively after validating webhook/provider authenticity, successful status, matching amount/currency, reservation reference, and exclusive `< 20 min` validation deadline; manual admin confirmation MUST be prohibited (`RF08`, `RN-14`, `DEC-012`, `DEC-028`).
- **FR-005**: System MUST process synchronous payment results and Culqi webhooks idempotently so duplicate events never duplicate confirmation, logical charge, or notification (`RN-15`, `RN-16`, `RS08`, `RS09`).
- **FR-006**: System MUST handle rejections before 15 minutes by preserving `pending` for retries without resetting the timer, showing a clear Culqi reason or «No se pudo procesar el pago»; definitive rejections during the 5-minute tolerance MUST immediately cancel the reservation and release holds once (`DEC-013`, `DEC-024`, `DEC-027`, `DEC-122`).
- **FR-007**: System MUST treat unknown/timeout results as «pago en verificación», blocking new payment attempts and voluntary cancellation until official reconciliation or the 20-minute cutoff (`DEC-013`, `DEC-024`).
- **FR-008**: System MUST open full-amount `RefundCase` records for late payments on `cancelled` reservations, duplicate payments on `confirmed` reservations, and amount/currency-observed payments (keeping observed `pending` reservations locked until minute 20) (`DEC-001`, `DEC-120`, `DEC-126`–`DEC-128`).
- **FR-009**: System MUST execute refunds via Culqi ONLY after explicit `admin` authorization (tracked against the 1 Peru business-day SLA), preventing double execution, supporting retry on failure, notifying the client, and recording date, amount, reference, and observation (`DEC-017`, `DEC-121`, `DEC-123`–`DEC-125`).
- **FR-010**: System MUST display a server-synchronized 15-minute countdown and exact deadline on reservation detail and payment views, switching to «Plazo de pago vencido» and disabling payment upon expiry (`DEC-129`–`DEC-132`).
- **FR-011**: System MUST audit payment initiation, outcomes, observations, and refund authorizations/executions without storing card data or secrets (`RF23`, `RN-18`, `RN-28`, `DEC-015`).

### Key Entities

- **PaymentAttempt**: Tracks each payment initiation (`ReservationId`, `AccountId`, `Method`: `card`/`yape`, `Amount` in `PEN`, `Status`, `ProviderRequestRef`).
- **ExternalPayment**: Persisted provider charge record (`Provider: "culqi"`, `ProviderTransactionId`, `AttemptId`, `ReservationId`, `Amount`, `Status`, `OccurredAtUtc`).
- **ProcessedWebhookEvent**: Idempotency ledger (`Provider`, `ExternalEventId`, `EventType`, `ProcessedAtUtc`) enforcing unique webhook consumption.
- **RefundCase**: Traceable refund workflow (`ReservationId`, `PaymentAttemptId`, `ExternalPaymentId`, `Amount`, `Status`, `Reason`, `ProviderRefundId`, `AuthorizedByAdminId`, `AuthorizedAtUtc`, `ExecutedAtUtc`, `LastError`, `EvidenceJson`).

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: 0% of unpaid or amount/currency-mismatched reservations transition to `confirmed` (`RN-14`, `DEC-126`).
- **SC-002**: 100% of duplicate Culqi webhook deliveries produce zero duplicate confirmations, charges, or customer emails (`RN-16`, `AC07`).
- **SC-003**: 100% of payment attempts and audit records contain zero PAN/CVV or secret fields (`RN-18`, `AC04`).
- **SC-004**: 100% of late, duplicate, and observed successful charges create an auditable `RefundCase` executable only upon explicit `admin` authorization (`DEC-001`, `DEC-124`).

## Assumptions

- Culqi API credentials and HMAC webhook secrets are supplied via environment variables (`Culqi__SecretKey`, `Culqi__WebhookSecret`); local and automated test environments run with deterministic simulated fallback when live keys are absent.
- Customer confirmation receipts, refund-in-progress notices, and admin operational alerts are dispatched via `004-notificaciones`.
- Automatic cancellation on 15/20-minute expiration is handled by `003-vencimiento`.
