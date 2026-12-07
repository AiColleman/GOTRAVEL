# Feature Specification: Gestión de Perfil, Cambio de Correo y Baja Lógica de Cuenta

**Feature Branch**: `008-perfil`

**Created**: 2026-11-02

**Status**: Implemented

**Input**: Requisito de sistema `RF12`, historias de usuario `HU-12`, `HU-13` (P3), reglas `RN-25`, `RN-28`–`RN-30`, decisiones `DEC-180`–`DEC-187` (origen documental: `docs/01-analisis-de-sistema/` y `sdd/specs/008-perfil/spec.md` v0.1).

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Consultar y actualizar datos básicos del propio perfil (Priority: P3)

Como cliente titular autenticado (`HU-12`), quiero consultar mi perfil y actualizar únicamente mis campos permitidos (nombre completo y teléfono opcional) manteniendo activas mis sesiones y sin afectar el historial de reservas.

**Why this priority**: Permite al cliente mantener actualizada su información personal con aislamiento estricto de cuenta (`RN-25`).

**Independent Test**: Consultar `GET /api/v1/profile`, actualizar nombre y teléfono vía `PUT /api/v1/profile`, validar rechazo de nombre vacío o campos no autorizados y comprobar conservación de sesiones activas y auditoría.

**Acceptance Scenarios**:

1. **Given** un cliente activo autenticado, **When** consulta su perfil, **Then** visualiza su nombre, teléfono disponible, correo vigente, estado de verificación y cualquier solicitud pendiente de cambio de correo.
2. **Given** un cliente activo que actualiza nombre no vacío y teléfono opcional (o limpia teléfono), **When** guarda los cambios, **Then** el sistema actualiza únicamente su propia cuenta, conserva sus sesiones vigentes, preserva intactos los datos históricos de reservas y registra la auditoría.

---

### User Story 2 - Solicitar y confirmar cambio de correo electrónico con cierre global de sesiones (Priority: P3)

Como cliente titular autenticado (`RF12`, `DEC-180`–`DEC-185`), quiero solicitar un cambio de correo electrónico verificado mediante enlace único al nuevo correo, de modo que mi correo actual permanezca vigente hasta la confirmación y al completarse se cierren todas mis sesiones y se notifique a ambos correos.

**Why this priority**: Protege la identidad del titular ante cambios de correo no autorizados sin romper vinculaciones Google previas ni reservas históricas.

**Independent Test**: Solicitar cambio a un correo nuevo (único), emitir una segunda solicitud verificando que invalida la anterior, confirmar con el token más reciente comprobando cambio de correo verificado, cierre de todas las sesiones, aviso al correo anterior y nuevo, y rechazo del correo anterior como credencial.

**Acceptance Scenarios**:

1. **Given** un cliente activo que solicita cambiar su correo a una dirección válida y no registrada, **When** envía la solicitud con confirmación expresa, **Then** el sistema envía un enlace único de verificación al nuevo correo, invalida cualquier solicitud previa de cambio y mantiene vigente el correo actual hasta la confirmación.
2. **Given** la confirmación del enlace vigente de cambio de correo (si el nuevo correo sigue libre), **When** se aplica el cambio, **Then** el nuevo correo queda verificado como vigente, el correo anterior deja de servir como acceso, se invalidan enlaces antiguos, se cierran todas las sesiones (`SecurityVersion++`), se conservan vinculaciones Google previas y se envían avisos de seguridad a ambos correos sin secretos ni enlaces de acceso.

---

### User Story 3 - Solicitar baja lógica de cuenta protegiendo operaciones activas e historial (Priority: P3)

Como cliente titular activo (`HU-13`, `DEC-182`), quiero solicitar la baja lógica de mi cuenta no administrativa cuando no tenga operaciones financieras ni reservas activas, revocando todo acceso futuro pero conservando reservas pasadas, pagos y auditoría.

**Why this priority**: Cumple el derecho del cliente a cerrar su cuenta sin comprometer integridad financiera, auditoría ni cuentas administrativas (`RN-30`).

**Independent Test**: Intentar cerrar una cuenta con reserva `pending`/`confirmed` o devolución abierta (rechazado informando el bloqueo), intentar cerrar una cuenta `admin` (rechazado), y cerrar una cuenta `client` sin bloqueos verificando baja lógica, revocación de tokens/enlaces, bloqueo de login/registro duplicado y restricción de PII en `010-clientes-auditoria`.

**Acceptance Scenarios**:

1. **Given** un cliente titular que tiene al menos una reserva `pending` o `confirmed`, un pago pendiente de resolución o una devolución abierta, **When** solicita la baja de cuenta, **Then** el sistema rechaza la baja indicando la situación bloqueante sin cancelar reservas ni ejecutar devoluciones automáticamente.
2. **Given** un cliente titular sin bloqueos activos (y no `admin`) que confirma expresamente su baja, **When** el sistema procesa la baja lógica, **Then** marca la cuenta como cerrada (`Closed` + `DeletedAtUtc`), revoca todas las sesiones y enlaces pendientes, conserva reservas/pagos/auditoría y correo bajo unicidad (impidiendo reactivación), y anonimiza su PII en listados/CSV de clientes (`010-clientes-auditoria`).

---

### Edge Cases

- **Cuenta administrativa (`HU-13`)**: Una cuenta con rol `admin` nunca puede darse de baja a través de este flujo.
- **Fallo de entrega de correo tras cambio aplicado (`RF-22`)**: Un fallo en Resend al enviar avisos de cambio de correo no revierte el cambio local ya aplicado.
- **Cobro/devolución tardía posterior a baja (`RF-33`)**: No reactiva la cuenta dada de baja; se procesa financieramente mediante `002-pagos`.
- **Fallo de auditoría (`RF-35`)**: Si falla la escritura de auditoría de una actualización/baja controlable, la operación se revierte (fail-closed).

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: System MUST allow active authenticated account owners to view and update only their permitted basic fields (`FullName` non-empty after trim, optional `Phone`) without altering email, sessions, or historical bookings (`RF12`, `HU-12`, `RN-25`, `DEC-180`).
- **FR-002**: System MUST support verified email-change requests using a single-use expiring token sent to the new unique email, invalidating superseded requests and keeping the current email active until confirmation (`DEC-180`, `DEC-181`, `DEC-185`).
- **FR-003**: System MUST re-verify uniqueness on email-change confirmation, atomically apply the verified new email, revoke all active sessions and old pending links, preserve existing Google links, and dispatch security notices (without secrets/access links) to both old and new addresses (`DEC-181`, `DEC-183`, `DEC-184`).
- **FR-004**: System MUST block logical account closure while any `pending`/`confirmed` reservation, unresolved payment, or open refund case exists, and MUST prohibit closing `admin` accounts via this flow (`HU-13`, `DEC-182`).
- **FR-005**: System MUST perform logical closure (never physical deletion) preserving reservations, payments, audit logs, and email uniqueness, revoking all sessions and pending tokens, blocking reactivation, and restricting PII in `010-clientes-auditoria` (`HU-13`, `RN-30`).
- **FR-006**: System MUST require explicit user confirmation for email change and account closure, audit all applied profile operations fail-closed without secrets/tokens, and guarantee idempotency (`RF23`, `RN-28`, `RN-29`).

### Key Entities

- **User**: Stores `Email`, `NormalizedEmail`, `PendingEmail`, `PendingNormalizedEmail`, `EmailChangeTokenHash`, `EmailChangeRequestedAtUtc`, `EmailChangeExpiresAtUtc`, `Status` (`Active`/`Closed`), `SecurityVersion`, `DeletedAtUtc`.
- **UserProfile**: Stores `FullName` and optional `Phone`.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: 100% of closure requests with active `pending`/`confirmed` reservations, unresolved payments, or open refunds are rejected without modifying those operations (`DEC-182`).
- **SC-002**: 100% of applied email changes and account closures immediately invalidate all existing refresh tokens and prior verification/reset links (`DEC-183`, `HU-13`).
- **SC-003**: 100% of closed client accounts expose only ID, closed status, and reservation count in `010-clientes-auditoria` listings and CSV exports (`AC05`, `RN-30`).

## Assumptions

- Security notices and new-email verification messages are delivered asynchronously via `004-notificaciones`.
- In Development environments only, `/api/v1/profile/dev/email-change-token` exposes the generated token for automated testing without live email credentials.
