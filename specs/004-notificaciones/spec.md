# Feature Specification: Notificaciones y Comprobantes por Correo (Resend)

**Feature Branch**: `004-notificaciones`

**Created**: 2026-10-31

**Status**: Implemented

**Input**: Requisito de sistema `RF09`, historia de usuario `HU-09`, reglas `RN-16`, `RN-18`, `RN-28`, decisiones `DEC-135`–`DEC-141`, `DEC-152`, `DEC-166`, `DEC-170`, `DEC-173`, `DEC-176` (origen documental: `docs/01-analisis-de-sistema/`, `sdd/specs/004-notificaciones/spec.md` v0.1 y `complemento-contratos.md` `004-C` v0.1).

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Recibir comprobante por correo tras pago confirmado (Priority: P1)

Como cliente propietario (`HU-09`), quiero recibir automáticamente un comprobante por correo mediante Resend después de confirmarse mi pago, con todos los datos esenciales de mi reserva y pago, sin duplicados y sin exponer datos sensibles de tarjeta.

**Why this priority**: Brinda respaldo tangible del viaje confirmado al cliente de forma desacoplada y confiable (`AC02`, `ADR-008`).

**Independent Test**: Confirmar un pago válido y verificar creación de entrega en outbox (`NotificationDelivery`), despacho mediante Resend, ausencia de duplicados ante reenvío del mismo evento y conservación del estado `confirmed` si el proveedor falla.

**Acceptance Scenarios**:

1. **Given** una reserva que transiciona a `confirmed` tras un pago validado, **When** se genera la notificación de comprobante, **Then** el sistema persiste una entrega en outbox para el correo del propietario incluyendo identificador de reserva, cliente, oferta, alojamiento opcional, fechas, viajeros, total en `PEN`, referencia/fecha de pago y estado `confirmed`, sin PAN/CVV ni secretos, y la despacha mediante Resend.
2. **Given** la recepción duplicada del mismo evento de pago o un reintento automático tras fallo transitorio, **When** se procesa la notificación, **Then** el sistema evita generar o enviar comprobantes duplicados para el mismo evento.
3. **Given** un fallo temporal o persistente de Resend o un correo rebotado/inválido, **When** falla el envío, **Then** la reserva permanece `confirmed`, el intento queda registrado con error/estado y se crea una incidencia administrativa (`NotificationIncident`) con correo enmascarado.

---

### User Story 2 - Avisos operativos al administrador, incidencias y reenvío manual único (Priority: P2)

Como administrador (`DEC-135`–`DEC-140`, `004-C`), necesito recibir alertas operativas accionables (pago observado, fallo de devolución, fallo de vencimiento, fallo persistente de correo o auditoría) y gestionar incidencias de notificación con opción de solicitar un reenvío manual único y auditado.

**Why this priority**: Permite atender excepciones financieras y operativas oportunamente sin exponer PII innecesaria ni permitir tormentas de reenvíos.

**Independent Test**: Simular un rebote/fallo de Resend mediante webhook Svix, consultar el listado/detalle de incidencias como `admin` verificando enmascaramiento del destinatario (`bo***@example.test`) y ejecutar un reenvío manual comprobando idempotencia y auditoría.

**Acceptance Scenarios**:

1. **Given** un pago observado, fallo de devolución, fallo persistente de vencimiento o rebote de correo reportado por webhook de Resend, **When** ocurre el evento, **Then** el sistema registra una `NotificationIncident` con reserva/entrega, motivo, fecha, acción requerida y destinatario enmascarado visible únicamente a administradores activos.
2. **Given** una entrega fallida con incidencia abierta, **When** un administrador solicita su reenvío manual con `Idempotency-Key`, **Then** el sistema ejecuta un único reenvío auditado sin duplicarlo ante solicitudes repetidas; si vuelve a fallar, registra el fallo sin reintentos infinitos no controlados.

---

### User Story 3 - Contratos de avisos transaccionales transversales (`004-C`) (Priority: P2)

Como cliente o administrador (`004-C`), necesito que los avisos de devolución en gestión, cancelación administrativa confirmada, verificación de correo, recuperación de contraseña y cambio de correo respeten los destinatarios autorizados y la trazabilidad sin mezclar datos de otros clientes.

**Why this priority**: Unifica el canal de correo transaccional de todo el monolito bajo las mismas garantías de privacidad, seguridad e idempotencia.

**Independent Test**: Disparar flujos de verificación, recuperación de contraseña, cambio de correo, cancelación administrativa y autorización de devolución verificando encolamiento en `NotificationDelivery` al destinatario exacto sin filtrar tokens en auditoría/incidencias.

**Acceptance Scenarios**:

1. **Given** una devolución autorizada/ejecutada (`002-pagos`) o una cancelación administrativa de reserva confirmada (`009-administracion-reservas`), **When** se completa la operación, **Then** se notifica al cliente propietario que la devolución está en gestión con datos de su propia reserva.
2. **Given** un aviso de verificación de correo, recuperación de contraseña o cambio de correo (`005-identidad`, `008-perfil`), **When** se despacha, **Then** se envía únicamente al destinatario correspondiente sin renovar enlaces expirados desde el módulo de notificaciones ni exponer secretos en logs o incidencias.

---

### Edge Cases

- **Reserva aún `pending`**: Nunca se genera comprobante de pago antes de que la reserva esté `confirmed`.
- **Rebote reportado por webhook Resend**: Se valida firma Svix, se actualiza la entrega y se abre incidencia con correo enmascarado sin revertir la reserva ni el pago.
- **Aislamiento de cliente (`AC05`)**: Ningún cliente recibe avisos operativos administrativos ni datos de reservas ajenas.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: System MUST enqueue a transactional receipt notification upon payment confirmation (`confirmed`) containing reservation ID, customer, offer, optional lodging, dates, travelers, `PEN` total, payment date/reference, and `confirmed` status, excluding card data and secrets (`RF09`, `HU-09`, `RN-18`, `DEC-136`).
- **FR-002**: System MUST NOT generate a payment receipt prior to `confirmed` status and MUST NEVER roll back a confirmed payment when email delivery fails or bounces (`ADR-008`, `AC02`, `DEC-137`, `DEC-139`).
- **FR-003**: System MUST persist every delivery attempt (`NotificationDelivery`) with template, masked recipient, status, provider reference, retry count, and error details, ensuring idempotency across duplicate events and retries (`RN-16`, `RN-28`, `HU-09`).
- **FR-004**: System MUST retry transient email failures asynchronously via outbox dispatch and open an admin-visible `NotificationIncident` (with masked email) upon persistent failure or Resend bounce/complaint webhook (`DEC-137`, `DEC-139`).
- **FR-005**: System MUST allow active `admin` users to inspect notification incidents and trigger a single audited, idempotent manual resend of a failed delivery (`DEC-138`).
- **FR-006**: System MUST send operational alerts exclusively to active administrators for observed payments, failed refunds, failed expirations, and audit recovery faults, identifying reservation, reason, date, and required action (`DEC-135`, `DEC-140`, `004-C`).
- **FR-007**: System MUST dispatch customer notices for refund-in-progress, admin cancellation, email verification, password reset, and email change requests using authorized recipients from `005-identidad`/`008-perfil` (`004-C`, `DEC-152`, `DEC-173`).

### Key Entities

- **NotificationDelivery**: Outbox delivery record (`Template`, `RecipientEmail`, `RecipientMasked`, `Subject`, `BodySummary`, `Status`, `Provider: "resend"`, `ProviderMessageId`, `RetryCount`, `NextRetryAtUtc`, `LastError`, `CorrelationId`, `SentAtUtc`, `DeliveredAtUtc`).
- **NotificationIncident**: Operational incident linked to a failed/bounced delivery (`DeliveryId`, `DeliveryPublicId`, `Type`, `Status`, `RecipientMasked`, `Detail`, `ResolvedAtUtc`, `ResolvedByAdminId`).

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: 100% of email provider outages or bounces leave confirmed reservations intact in `confirmed` status (`AC02`).
- **SC-002**: 100% of duplicate confirmation webhooks produce 0 duplicate email deliveries (`RN-16`).
- **SC-003**: 100% of admin incident views mask recipient email addresses and expose 0 tokens or card numbers (`AC05`, `RN-18`).

## Assumptions

- Resend API key and Svix webhook secret are configured via environment variables (`Resend__ApiKey`, `Resend__WebhookSecret`); local/test runs operate with deterministic simulated delivery when live API key is absent.
- Recipient emails and active administrator roles originate from `005-identidad` and `008-perfil`.
