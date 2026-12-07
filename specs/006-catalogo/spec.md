# Feature Specification: Catálogo Turístico Público y Administrativo (Tours y Paquetes)

**Feature Branch**: `006-catalogo`

**Created**: 2026-10-30

**Status**: Implemented

**Input**: Requisitos de sistema `RF01`, `RF02`, `RF13`, historias de usuario `HU-01`, `HU-02`, `HU-14`, `HU-15`, reglas `RN-01`–`RN-03`, `RN-05`, `RN-07`–`RN-08`, `RN-26`, `RN-28`, `RN-30`, y decisiones `DEC-004`, `DEC-005`, `DEC-025`, `DEC-031`, `DEC-032`, `DEC-044`, `DEC-053`–`DEC-107` (origen documental: `docs/01-analisis-de-sistema/` y `sdd/specs/006-catalogo/spec.md` v0.46).

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Explorar catálogo público de Tours y Paquetes con filtros (Priority: P1)

Como visitante (`HU-01`), quiero explorar sin registrarme todos los tours y paquetes turísticos activos con salidas reservables, ordenados alfabéticamente en secciones separadas, y filtrarlos por precio visible, duración, rango de fechas de salida o destino.

**Why this priority**: Permite descubrimiento público sin fricción de toda la oferta comercial y soporta el tráfico principal de lectura (`AC01`).

**Independent Test**: Consultar `GET /api/v1/catalog/tours` y `GET /api/v1/catalog/packages` de forma anónima, validar exclusión de ofertas inactivas o sin salidas reservables, orden alfabético, combinación AND de filtros, mensaje «El rango no es válido» ante rangos invertidos y «No se encontraron resultados» con limpieza de filtros.

**Acceptance Scenarios**:

1. **Given** tours y paquetes activos con salidas futuras reservables, **When** un visitante consulta el catálogo sin iniciar sesión, **Then** el sistema muestra Tours y Paquetes en secciones separadas en orden alfabético ascendente, con imagen principal, título, descripción compartida, duración (`horas` o `días`), precio normal (y tachado + precio rebajado + porcentaje entero informativo si tiene descuento).
2. **Given** un tour o paquete activo sin ninguna salida reservable o inactivo/eliminado lógicamente, **When** se consulta el listado público, **Then** se excluye del catálogo público (y si una sección queda sin ofertas visibles, se oculta su sección y enlace).
3. **Given** filtros combinados de precio visible, duración (`1 día = 24 horas`), rango inclusivo de fechas en hora Perú y texto de destino (en nombre o descripción), **When** el visitante filtra, **Then** solo se devuelven coincidencias que cumplen todos los filtros; rangos invertidos responden «El rango no es válido» y consultas sin coincidencias muestran «No se encontraron resultados» y «Limpiar filtros».

---

### User Story 2 - Consultar detalle completo, itinerario por días y salidas reservables (Priority: P1)

Como visitante (`HU-02`), quiero consultar el detalle completo de un tour o paquete activo —incluyendo descripción, galería de fotos, itinerario por días, condiciones, precios y salidas disponibles— para decidir mi reserva.

**Why this priority**: Proporciona la información contractual y de disponibilidad necesaria antes de reservar (`001-reservas`).

**Independent Test**: Consultar `GET /api/v1/catalog/{type}/{id}` para una oferta activa (devuelve galería, itinerario ordenado por días, precios y salidas) y para una inexistente/inactiva/sin salidas (devuelve `404` / «Oferta no disponible»).

**Acceptance Scenarios**:

1. **Given** un tour o paquete activo con al menos una salida reservable, **When** un visitante abre su detalle por enlace o tarjeta, **Then** recibe la descripción completa, duración, galería de fotos, itinerario agrupado por días con actividades ordenadas, condiciones, precios/descuentos vigentes y salidas con su precio propio y cupos.
2. **Given** un enlace directo a una oferta inexistente, inactiva o sin salidas reservables, **When** el visitante accede, **Then** el sistema responde `404` («Oferta no disponible») sin exponer borrador ni permitir reserva.

---

### User Story 3 - Administrar ofertas, precios, descuentos, itinerarios y salidas (Priority: P2)

Como administrador (`HU-14`), quiero crear ofertas (en estado desactivado inicial), editarlas, configurar su precio base y descuentos opcionales, gestionar su itinerario compartido por días y administrar salidas con fechas futuras, cupos y precios propios en `PEN`.

**Why this priority**: Permite mantener viva la oferta comercial protegiendo reservas pendientes o confirmadas existentes.

**Independent Test**: Crear una oferta como `admin` (nace desactivada), intentar activarla incompleta (rechazada), completarla con itinerario/precio/imagen y activarla, probar descuentos (`0 < rebajado < normal`), rechazo al reducir cupos bajo compromisos o reprogramar salidas/itinerario con reservas activas.

**Acceptance Scenarios**:

1. **Given** un administrador autenticado que crea un tour o paquete, **When** guarda los datos, **Then** la oferta se persiste desactivada y solo puede activarse cuando cuenta con título, descripción, precio normal `> 0` (`PEN`), duración entera positiva (`horas` o `días`), itinerario por días, al menos una imagen válida y condiciones completas, sin duplicar nombre activo del mismo tipo (insensible a mayúsculas/espacios).
2. **Given** un administrador que define descuentos opcionales en oferta o salida, **When** ingresa el precio final rebajado, **Then** el sistema exige `0 < precio rebajado < precio normal`, muestra el porcentaje entero redondeado hacia abajo (o «Menos del 1 %» si `< 1%`) y aplica al reservar el precio de la salida sin acumular promociones de tarjeta.
3. **Given** una salida u oferta que ya tiene reservas `pending` o `confirmed`, **When** el administrador intenta reducir cupos por debajo de los compromisos, cambiar fecha/hora de esa salida o editar el itinerario compartido, **Then** el sistema rechaza el cambio preservando datos e importes históricos y audita todo cambio administrativo aplicado.

---

### User Story 4 - Retirar (desactivar / baja lógica) ofertas o salidas preservando historial (Priority: P2)

Como administrador (`HU-15`), quiero desactivar o retirar una oferta o salida para impedir nuevas reservas sin afectar ni cancelar reservas existentes ni romper el historial.

**Why this priority**: Garantiza continuidad operativa y preservación de contratos históricos (`RN-30`, `DEC-032`).

**Independent Test**: Desactivar una oferta o salida con reservas `pending`/`confirmed`, verificar que desaparece del catálogo público y bloquea nuevas reservas mientras las reservas existentes conservan sus datos, cupos y plazos originales.

**Acceptance Scenarios**:

1. **Given** una oferta o salida activa con reservas vigentes, **When** el administrador la desactiva, **Then** se excluye inmediatamente del catálogo público y de nuevas reservas, pero las reservas ya creadas (incluidas `pending`) conservan sus condiciones, importes y plazos normales.

---

### Edge Cases

- **Reprogramación de salida sin reservas (`DEC-086`, `DEC-087`)**: Permitida a fecha futura en hora Perú; NO desplaza automáticamente las propuestas hoteleras asociadas y las oculta al cliente hasta que el administrador ajuste sus fechas en `007-hoteles`.
- **Salida sin precio normal propio (`DEC-077`)**: No es reservable; el precio base de tarjeta nunca se usa como sustituto de reserva.
- **Edición que deja oferta publicada incompleta (`DEC-074`)**: Rechazada conservando el estado previo; no desactiva automáticamente la oferta.
- **Sin acumulación de descuentos (`DEC-066`)**: La reserva usa exclusivamente el precio vigente de la salida elegida (rebajado si existe, o normal).

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: System MUST allow anonymous browsing of active tours and packages with at least one reservable departure in separate alphabetically ordered sections, excluding inactive or logically deleted offers (`RF01`, `HU-01`, `RN-01`, `DEC-069`, `DEC-071`–`DEC-073`, `DEC-076`).
- **FR-002**: System MUST support combinable (AND) public filters by visible card price, duration range (`1 day = 24 hours`), inclusive departure date range in Peru time, and destination substring in name or description, rejecting inverted ranges with «El rango no es válido» (`DEC-094`–`DEC-106`).
- **FR-003**: System MUST expose complete offer detail anonymously (shared description, integer duration in hours/days, gallery, day-by-day ordered itinerary, conditions, prices/discounts, and reservable departures), returning `404` («Oferta no disponible») for missing/hidden offers (`RF02`, `HU-02`, `DEC-044`, `DEC-054`, `DEC-055`, `DEC-070`, `DEC-075`, `DEC-080`–`DEC-082`).
- **FR-004**: System MUST allow only `admin` users to create offers (initially inactive), edit metadata/itinerary/pricing/departures, activate only complete unique-named offers (`title`, `description`, `price > 0`, integer `duration`, `itinerary`, `≥1 image`, `conditions`), and deactivate/soft-delete offers or departures without altering existing reservations (`RF13`, `HU-14`, `HU-15`, `RN-01`, `RN-02`, `RN-26`, `RN-30`, `DEC-032`, `DEC-053`, `DEC-074`, `DEC-079`, `DEC-091`, `DEC-092`).
- **FR-005**: System MUST support optional admin-defined final discounted prices (`0 < discounted < normal` in `PEN`, 2 decimals) on offers and departures independently, displaying strikethrough normal price, discounted price, and floored integer percentage (or «Menos del 1 %»), with no stacking at booking (`DEC-056`–`DEC-067`, `DEC-077`, `DEC-085`).
- **FR-006**: System MUST reject departure capacity reductions below active commitments (`DEC-025`), departure date/time changes when `pending`/`confirmed` reservations exist (`DEC-068`), and itinerary changes when any departure has `pending`/`confirmed` reservations (`DEC-088`–`DEC-090`).
- **FR-007**: System MUST audit all applied administrative changes to offers, departures, pricing, discounts, and itineraries with actor, entity, timestamp, and changes (`RF23`, `RN-28`, `DEC-078`).

### Key Entities

- **Offer**: Tourist offer aggregate (`Type`: `Tour`/`Package`, `Name`, `NormalizedKey`, `Description`, `DurationValue`, `DurationUnit`: `Hours`/`Days`, `PriceNormal`, optional `PriceDiscounted`, `Conditions`, `IsActive`, `DeletedAtUtc`).
- **OfferItineraryDay**: Shared day-ordered itinerary step (`OfferId`, `DayNumber`, `Title`, `Activities`).
- **TourDeparture**: Reservable scheduled departure (`OfferId`, `StartsAtUtc`, `EndsAtUtc`, `CapacityTotal`, `CapacityCommitted`, optional `PriceNormal`, optional `PriceDiscounted`, `IsActive`, `DeletedAtUtc`, `RowVersion`).

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: Public catalog read endpoints achieve `p95 ≤ 300 ms` under normal load (`54.34 ms` measured at 50 VUs, `0.00%` HTTP 5xx up to 2,000 VUs) (`AC01`, `AC03`).
- **SC-002**: 100% of inactive, incomplete, or zero-departure offers are excluded from public catalog responses (`RN-01`, `DEC-069`).
- **SC-003**: 100% of attempts to reduce capacity below active commitments or mutate itineraries/schedules with active bookings are rejected (`DEC-025`, `DEC-068`, `DEC-090`).

## Assumptions

- Offer image upload, magic-byte validation (`JPG`/`PNG`/`WebP`, `≤ 5 MB`), and gallery publication are governed by `012-multimedia`.
- Public catalog caching (`IMemoryCache` Decorator) accelerates descriptive reads only and is invalidated immediately on admin writes (`ICacheInvalidator`); booking seat checks always read PostgreSQL directly (`RP06`).
