# Feature Specification: Indicadores Operativos y Reportes Administrativos en PDF

**Feature Branch**: `011-reportes`

**Created**: 2026-11-02

**Status**: Implemented

**Input**: Requisito de sistema `RF16`, historia de usuario `HU-19` (P3), regla `RN-26`, decisiones `DEC-188`–`DEC-193`, `DEC-196`, `DEC-198` (origen documental: `docs/01-analisis-de-sistema/` y `sdd/specs/011-reportes/spec.md` v0.1).

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Consultar indicadores operativos y financieros calculados en backend (Priority: P3)

Como administrador (`HU-19`), quiero generar y consultar indicadores oficiales calculados exclusivamente en el backend a partir de datos persistidos para un período en hora Perú (y opcionalmente oferta o hotel), separando claramente contratos históricos de movimientos reales de dinero por moneda.

**Why this priority**: Evita confusión contable entre reservas sin pagar, importes históricos contratados y cobros/devoluciones reales ejecutados (`DEC-188`–`DEC-191`).

**Independent Test**: Crear un reporte con `POST /api/v1/admin/reports`, consultar resumen (`GET /api/v1/admin/reports/{id}`) y filas (`GET /api/v1/admin/reports/{id}/rows`), verificando separación entre bloque operativo/contratado y bloque de movimientos financieros por moneda, referencia temporal fija y rechazo `403` a clientes.

**Acceptance Scenarios**:

1. **Given** un administrador autenticado que selecciona un período válido (días completos inclusivos en hora Perú) y opcionalmente una oferta y/o hotel, **When** genera el reporte, **Then** el backend calcula sobre datos históricos persistidos: (a) bloque operativo (reservas creadas en el período por estado, viajeros turísticos, desglose por oferta y por hotel, importes históricos turístico/hotelero/total en `PEN`) y (b) bloque financiero (cobros reales confirmados en sus fechas, incidencias tardías/excedentes/observadas separadas sin duplicar, devoluciones ejecutadas confirmadas en sus fechas y diferencia neta por moneda sin mezclar monedas).
2. **Given** la consulta generada con su instante de referencia (`ReferenceAtUtc`), **When** ocurren nuevas reservas o cambios posteriores, **Then** el reporte conserva exactamente la captura de su instante de referencia sin recálculo silencioso; actualizar requiere crear una nueva consulta.

---

### User Story 2 - Exportar reporte oficial a PDF sin datos personales de clientes (Priority: P3)

Como administrador (`HU-19`, `DEC-192`, `DEC-193`), quiero generar y descargar en PDF el mismo reporte oficial consultado —incluyendo resumen, desgloses y listado de reservas del período— garantizando que no contiene datos personales de clientes ni datos de tarjeta.

**Why this priority**: Permite compartir reportes operativos/directivos con fidelidad exacta a la consulta vista y protección estricta de privacidad (`AC05`).

**Independent Test**: Solicitar PDF (`POST /api/v1/admin/reports/{id}/pdf`) y descargar (`GET /api/v1/admin/reports/{id}/pdf`) verificando cabecera válida `%PDF-1.4`, coincidencia exacta con el snapshot del reporte, ausencia total de nombres/correos/teléfonos/IDs de cliente o tarjetas y rechazo si expiró (`410 Gone`).

**Acceptance Scenarios**:

1. **Given** un reporte snapshot generado y vigente, **When** el administrador solicita y descarga el PDF, **Then** el sistema genera y entrega un archivo `application/pdf` con el resumen, desgloses, período, filtros, referencia temporal y todas las reservas del conjunto operativo (número de reserva, fechas, estado e importes históricos), excluyendo completamente nombres, correos, teléfonos, IDs de cliente y datos sensibles de tarjeta.
2. **Given** un período invertido o filtros inválidos, o una solicitud sin rol `admin`, **When** se intenta crear o descargar el reporte/PDF, **Then** el sistema rechaza la operación con error de validación o `403 Forbidden`.

---

### Edge Cases

- **Diferencia financiera negativa (`DEC-189`, `RF-23`)**: Cuando las devoluciones ejecutadas en el período superan los cobros confirmados, la diferencia neta se conserva negativa (no se trunca a cero).
- **Cobro observado en otra moneda (`RF-21`)**: Se muestra en una entrada separada por moneda sin convertir ni sumar a `PEN`.
- **Devoluciones pendientes o intentos fallidos (`RF-19`, `RF-24`)**: Nunca se suman como cobros reales ni devoluciones ejecutadas.
- **Sin inferir ocupación hotelera efectiva (`RF-17`)**: No se imputan huéspedes hoteleros a partir de viajeros turísticos o capacidad de habitación.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: System MUST restrict report creation, inspection, row listing, and PDF export strictly to authenticated `admin` users (`RF16`, `HU-19`, `RN-26`, `RS03`).
- **FR-002**: System MUST calculate all indicators exclusively on the backend from persisted historical records (never live catalog prices and never in the frontend) without mutating source data (`RF16`, `HU-19`, `RN-02`, `RP03`).
- **FR-003**: System MUST filter by inclusive full-day Peru-time period and optional `offerId` and/or `hotelId`, capturing a durable immutable snapshot with explicit `ReferenceAtUtc` (`DEC-188`, `DEC-190`, `DEC-193`).
- **FR-004**: System MUST compute the operational/contracted block (distinct reservations created in period by status, tourist travelers, breakdown by offer and hotel, historical tourist/lodging/total `PEN` sums clearly distinguished from actual cash inflows) (`DEC-188`, `DEC-191`).
- **FR-005**: System MUST compute the financial movements block separately by currency using each transaction's confirmed operation/execution date (real confirmed charges deduplicated by external ID, separated late/excess/observed indicators, confirmed executed refunds, and signed net difference `charges - refunds` without undefined fees/taxes) (`DEC-189`, `DEC-190`).
- **FR-006**: System MUST export a PDF document matching the exact captured report snapshot (summary, breakdowns, and all operational reservations with number, dates, status, and contracted amounts) with zero client PII (no names, emails, phones, client IDs) and zero card/secret data (`HU-19`, `DEC-192`, `DEC-193`, `AC05`).

### Key Entities

- **ReportSnapshot**: Immutable captured report (`RequestedByPublicId`, `ReferenceAtUtc`, `ExpiresAtUtc`, `Status`, `PdfStatus`, `RowsCount`, `FiltersJson`, `SummaryJson`, `RowsJson`, `PdfBytes`, `PdfFileName`, `PdfGeneratedAtUtc`).

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: 100% of generated PDFs are valid PDF 1.4 binaries matching their captured `ReportSnapshot` with 0 client PII or secret fields (`HU-19`, `AC05`).
- **SC-002**: 100% of financial totals separate currencies without conversion and count each confirmed external payment/refund strictly once (`DEC-189`, `DEC-190`).
- **SC-003**: Subsequent catalog edits or new reservations produce 0 drift on an existing `ReportSnapshot` and its exported PDF (`DEC-193`).

## Assumptions

- Report PDF generation is implemented natively in-process (`ReportPdfBuilder.cs`, pure PDF 1.4 without commercial-license third-party PDF dependencies).
- Reports complement rather than replace client/audit CSV exports in `010-clientes-auditoria`.
