# Feature Specification: Consulta Administrativa de Clientes, Auditoría Inmutable y Exportación CSV

**Feature Branch**: `010-clientes-auditoria`

**Created**: 2026-11-01

**Status**: Implemented

**Input**: Requisitos de sistema `RF15`, `RF23`, historia de usuario `HU-18` (P3) y auditoría de `HU-14`, `HU-15`, `HU-20`, reglas `RN-26`, `RN-28`–`RN-30`, decisiones `DEC-015`, `DEC-078`, `DEC-155`–`DEC-169` (origen documental: `docs/01-analisis-de-sistema/` y `sdd/specs/010-clientes-auditoria/spec.md` v0.3).

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Consultar clientes en modo solo lectura con protección por baja lógica (Priority: P3)

Como administrador (`HU-18`, `RF15`), quiero consultar de forma paginada el listado y detalle de clientes (con filtros combinados por nombre, correo, identificador, estado y fecha de registro en hora Perú) en modo estrictamente de solo lectura, viendo su cantidad real de reservas y respetando la anonimización de clientes con baja lógica.

**Why this priority**: Permite supervisar la cartera de clientes sin exponer credenciales, secretos ni datos personales de cuentas cerradas (`AC05`, `RN-30`).

**Independent Test**: Consultar `GET /api/v1/admin/clients` y `GET /api/v1/admin/clients/{id}` como `admin` verificando solo lectura, conteo exacto de reservas, anonimización de clientes cerrados (solo ID, estado y cantidad de reservas) y rechazo `403` para `client`.

**Acceptance Scenarios**:

1. **Given** un administrador autenticado que consulta clientes, **When** filtra por nombre/correo (coincidencia parcial insensible a mayúsculas), identificador, estado o rango inclusivo de fechas en hora Perú, **Then** recibe una lista paginada ordenada determinísticamente con perfil básico (nombre, correo, teléfono, verificación, estado, fecha de registro y cantidad única de reservas en todos los estados), excluyendo contraseñas, tokens y datos de tarjeta.
2. **Given** un cliente cuya cuenta tiene baja lógica (`008-perfil`), **When** un administrador consulta el listado o detalle, **Then** el sistema muestra únicamente el identificador, estado de baja y cantidad de reservas sin exponer nombre, correo ni teléfono.

---

### User Story 2 - Registrar, recuperar y consultar auditoría inmutable de operaciones críticas (Priority: P3)

Como administrador (`HU-18`, `RF23`), quiero consultar de forma paginada y filtrable el registro inmutable y de conservación indefinida de todas las operaciones críticas de `001`–`013` (clientes, administradores y procesos automáticos), con protección fail-closed en mutaciones controlables y recuperación automática de evidencia post-cobro.

**Why this priority**: Asegura trazabilidad completa (`AC09`), no repudio y resiliencia ante fallos sin perder evidencia financiera (`DEC-162`, `DEC-166`).

**Independent Test**: Consultar `GET /api/v1/admin/audit` y `GET /api/v1/admin/audit/{id}` filtrando por fecha, actor, acción (`reservation.auto_cancelled`, etc.), entidad, ID, correlación y resultado; verificar rechazo de mutación controlable si falla auditoría y recuperación mediante `PendingAuditEntry` para cobros irreversibles.

**Acceptance Scenarios**:

1. **Given** operaciones críticas ejecutadas en la plataforma (humanas o de sistema), **When** el administrador consulta la auditoría aplicando filtros combinados (fecha UTC/Perú, actor, acción, entidad, ID, correlación, resultado), **Then** recibe registros paginados de solo lectura con trazabilidad completa sin contraseñas, tokens ni datos de tarjeta; nunca existe operación para editar o eliminar registros de auditoría.
2. **Given** un fallo de persistencia de auditoría en una acción controlable, **When** se intenta aplicar la acción, **Then** el sistema revierte la operación e informa error; si el evento corresponde a un cobro ya realizado por Culqi, conserva el resultado financiero real y encola la recuperación de auditoría pendiente (`PendingAuditEntry`).

---

### User Story 3 - Exportar resultados filtrados de clientes y auditoría en CSV seguro (Priority: P3)

Como administrador (`DEC-160`, `DEC-164`–`DEC-168`), quiero generar y descargar exportaciones CSV completas y coherentes (con referencia temporal del inicio) de clientes o auditoría filtrada, protegidas contra inyección de fórmulas y validando permisos actuales y privacidad de baja lógica antes de descargar.

**Why this priority**: Permite análisis operativo offline manteniendo la integridad de datos, la privacidad vigente y la seguridad ante hojas de cálculo (`AC04`, `AC05`).

**Independent Test**: Crear exportación CSV de clientes y de auditoría, consultar estado, descargar verificando neutralización de fórmulas (`=`, `+`, `-`, `@`), anonimización de clientes cerrados concurrentemente y bloqueo si se pierden permisos administrativos.

**Acceptance Scenarios**:

1. **Given** un administrador que solicita exportar clientes o auditoría con filtros válidos, **When** descarga el archivo generado, **Then** recibe un CSV RFC-válido correspondiente a todos los registros de la captura de referencia inicial, con celdas potencialmente interpretables como fórmulas neutralizadas como texto inerte y sin datos sensibles.
2. **Given** un cliente que ejecutó baja lógica entre la solicitud y la descarga del CSV de clientes, **When** el administrador descarga el CSV, **Then** la fila del cliente dado de baja se restringe a ID, estado y cantidad de reservas (conservando la cuenta del snapshot inicial), y la descarga exige permisos `admin` vigentes en el momento de descarga.

---

### Edge Cases

- **Operación rechazada (`RF-21`)**: Nunca se presenta en auditoría como un cambio aplicado exitoso.
- **CSV sin resultados (`DEC-168`)**: Genera un archivo válido con encabezados y 0 filas de datos sin error.
- **Expiración de exportaciones (`ExportCleanupService`)**: Las exportaciones caducadas devuelven error explícito (`410 Gone`) sin re-ejecutar silenciosamente la consulta.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: System MUST restrict client listing/detail, audit listing/detail, and CSV exports strictly to authenticated `admin` users (`RF15`, `HU-18`, `RN-26`, `RS03`).
- **FR-002**: System MUST expose read-only paginated client views with AND-combined filters (name, email, ID, status, Peru-time registration date range) and deduplicated reservation counts across all statuses, excluding all credentials/secrets and limiting logically closed accounts to ID, closed status, and reservation count (`RF15`, `RN-18`, `RN-30`, `DEC-157`–`DEC-159`, `DEC-165`).
- **FR-003**: System MUST record immutable, indefinitely retained `AuditLog` entries in UTC for all critical operations across `001`–`013` (including `reservation.auto_cancelled`), capturing actor (`human`/`system`), action, entity, entity ID, correlation ID, result, and sanitized changes without secrets or card data (`RF23`, `RN-28`, `RN-29`, `DEC-155`, `DEC-156`).
- **FR-004**: System MUST fail closed (roll back controllable mutations) when audit persistence fails, and MUST preserve confirmed external payment outcomes via asynchronous `PendingAuditEntry` recovery (`DEC-162`, `DEC-166`).
- **FR-005**: System MUST support paginated audit queries with AND-combined filters (`fromDate`, `toDate`, `actor`, `action`, `entityType`, `entityId`, `correlationId`, `result`) and stable descending ordering (`DEC-157`, `DEC-168`).
- **FR-006**: System MUST generate snapshot-consistent CSV exports for filtered clients and audit records with proper quoting/escaping, spreadsheet formula-injection neutralization, live `admin` permission re-verification on download, and concurrent logical-closure PII redaction (`DEC-160`, `DEC-164`, `DEC-168`).

### Key Entities

- **AuditLog**: Append-only audit record (`Origin`, `OperationId`, `ActorType`, `ActorId`, `Action`, `EntityType`, `EntityId`, `OccurredAtUtc`, `RecordedAtUtc`, `CorrelationId`, `Result`, `ChangesJson`).
- **PendingAuditEntry**: Recovery queue entry for irreversible post-payment audit writes (`Status`, `RetryCount`, `MaxRetries`, `NextRetryAtUtc`, `RecoveredAtUtc`, `LastError`).
- **ExportJob**: Snapshot-backed CSV export record (`Kind`: `clients`/`audit`, `Status`, `RequestedByPublicId`, `ReferenceAtUtc`, `ExpiresAtUtc`, `FileName`, `CsvContent`, `SnapshotContent`, `RowCount`, `ContentHash`, `FiltersJson`).

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: 0% of audit records can be modified or deleted through any API endpoint (`RN-29`).
- **SC-002**: 100% of controllable mutations roll back cleanly when audit persistence fails, while 100% of confirmed external charges recover audit via `PendingAuditRecoveryWorker` without charge rollback (`AC02`, `AC09`).
- **SC-003**: 100% of exported CSV cells starting with formula prefixes (`=`, `+`, `-`, `@`) are neutralized as inert text, and 100% of closed accounts omit PII (`AC04`, `AC05`).

## Assumptions

- CSV exports are separate from operational/financial PDF reports governed by `011-reportes`.
- Expired `ExportJob` records are purged periodically by `ExportCleanupService`.
