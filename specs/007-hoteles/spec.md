# Feature Specification: Hoteles, Tipos de Habitación, Inventario y Propuestas de Alojamiento

**Feature Branch**: `007-hoteles`

**Created**: 2026-10-31

**Status**: Implemented

**Input**: Requisitos de sistema `RF17`, `RF20`, `RF24` (imágenes), historias de usuario `HU-21`, `HU-23` (`HU-22` referenciada), reglas `RN-01`, `RN-02`, `RN-11`–`RN-13`, `RN-26`, `RN-28`, `RN-30`, y decisiones `DEC-006`–`DEC-008`, `DEC-018`, `DEC-019`, `DEC-025`, `DEC-026`, `DEC-030`–`DEC-032`, `DEC-072`, `DEC-086`–`DEC-087`, `DEC-108`–`DEC-119` (origen documental: `docs/01-analisis-de-sistema/` y `sdd/specs/007-hoteles/spec.md` v0.2).

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Explorar catálogo público de Hoteles y detalle de habitaciones (Priority: P1)

Como visitante (`HU-21`), quiero explorar sin iniciar sesión todos los hoteles activos en orden alfabético —viendo su descripción, servicios, galería, tipos de habitación, capacidad y tarifa base por 24 horas— y consultar las propuestas de alojamiento disponibles asociadas a una salida turística concreta.

**Why this priority**: Permite conocer el alojamiento aliado antes de decidir una reserva compuesta (`001-reservas`) sin habilitar reservas hoteleras independientes.

**Independent Test**: Consultar `GET /api/v1/hotels`, `GET /api/v1/hotels/{id}` y `GET /api/v1/departures/{departureId}/lodging` de forma anónima verificando orden alfabético, indicador «Sin disponibilidad» cuando no hay inventario futuro, exclusión de inactivos («Hotel no disponible») y propuestas vinculadas estrictamente a la salida solicitada.

**Acceptance Scenarios**:

1. **Given** hoteles activos con al menos un tipo de habitación activo, **When** un visitante consulta el catálogo de hoteles sin filtros ni autenticación, **Then** el sistema muestra todos los hoteles activos en orden alfabético A–Z con imagen principal, nombre, descripción, lista libre de servicios y la tarifa base más baja entre sus tipos de habitación activos; si no tiene inventario futuro sigue visible indicando «Sin disponibilidad».
2. **Given** un visitante que abre el detalle de un hotel activo, **When** consulta el recurso, **Then** visualiza descripción, servicios, galería y todos los tipos de habitación activos con su capacidad, tarifa base (`PEN`) y fotos opcionales (sin placeholders si carece de fotos); si el hotel está inactivo o no existe, responde «Hotel no disponible».
3. **Given** una salida turística reservable con propuestas de alojamiento activas, **When** el visitante consulta las opciones de alojamiento de esa salida, **Then** el sistema devuelve únicamente las propuestas asociadas a esa salida ofreciendo automáticamente todos los tipos de habitación activos del hotel con su tarifa única y cupo disponible.

---

### User Story 2 - Administrar hoteles, servicios, tipos de habitación, inventario y propuestas (Priority: P2)

Como administrador (`HU-23`), quiero crear hoteles (en estado desactivado inicial), gestionar sus servicios (lista libre de textos), tipos de habitación con capacidad entera positiva y tarifa única (`PEN`), inventario compartido por tipo y fecha/noche, y propuestas de alojamiento por salida (múltiplos de 24 horas en hora Perú), protegiendo las reservas existentes.

**Why this priority**: Centraliza la operación hotelera con inventario compartido entre salidas y protege compromisos vigentes frente a reducciones o desactivaciones.

**Independent Test**: Crear hotel (nace inactivo), rechazar activación incompleta, agregar servicio/foto/tipo de habitación y activar, cargar inventario por fecha, asociar propuesta a salida, verificar rechazo al reducir inventario por debajo de compromisos vigentes y conservación de reservas al desactivar hotel/tipo/propuesta.

**Acceptance Scenarios**:

1. **Given** un administrador autenticado que crea un hotel, **When** intenta activarlo, **Then** el sistema exige nombre único activo (sin distinguir mayúsculas/espacios), descripción, al menos un servicio, al menos una imagen válida y al menos un tipo de habitación activo con capacidad entera `> 0` y tarifa base `> 0` (`PEN`, 2 decimales).
2. **Given** un administrador que gestiona inventario de un tipo de habitación por fecha/noche, **When** intenta reducir la cantidad total por debajo de las habitaciones comprometidas por reservas y retenciones vigentes en esa fecha, **Then** el sistema rechaza la reducción preservando los compromisos existentes.
3. **Given** un hotel asociado a múltiples salidas mediante propuestas de alojamiento, **When** los clientes reservan en salidas cuyas fechas coinciden, **Then** el inventario real por tipo y noche se comparte entre todas las propuestas sin duplicar stock, permitiendo estancias contiguas (salida == entrada siguiente) sin solapamiento.
4. **Given** un administrador que desactiva un hotel, tipo de habitación o propuesta, o reprograma una salida turística sin reservas (`006-catalogo`), **When** aplica el cambio, **Then** se excluye de nuevas reservas (y las propuestas de una salida reprogramada quedan ocultas al cliente hasta ajustar fechas) conservando intactas todas las reservas ya creadas y auditando cada cambio.

---

### Edge Cases

- **Sin reserva hotelera independiente (`DEC-108`, `RF-53`)**: Nunca se permite reservar un hotel sin una salida turística asociada (`001-reservas`).
- **Tarifa única por tipo de habitación (`DEC-114`)**: Una sola tarifa base por tipo de habitación para todas las salidas y períodos (sin tarifas por temporada ni por ocupante).
- **Sin filtros ni buscador propio en catálogo público de Hoteles (`DEC-115`)**: El listado público de hoteles se muestra completo y alfabético.
- **Sección vacía (`RF-12`)**: Si no existe ningún hotel públicamente visible, se oculta la sección y el enlace público.
- **Fotos de tipo de habitación opcionales (`DEC-116`)**: No bloquean la activación del tipo; sin fotos se muestra sin imagen ni placeholder ficticio.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: System MUST allow anonymous browsing of active hotels alphabetically (A–Z) with main image, name, description, free-text services, lowest active room rate, and full detail including room types and optional room photos (`RF17`, `HU-21`, `DEC-072`, `DEC-108`, `DEC-113`, `DEC-115`, `DEC-116`, `DEC-118`).
- **FR-002**: System MUST keep active hotels without future inventory visible with «Sin disponibilidad», exclude inactive/soft-deleted hotels («Hotel no disponible»), and hide the Hotels section when zero hotels are publicly visible (`RN-01`, `RN-30`, `DEC-109`).
- **FR-003**: System MUST restrict hotel/room-type/inventory/proposal administration strictly to `admin`, creating hotels initially inactive and requiring complete data (`name`, `description`, `≥1 service`, `≥1 image`, `≥1 valid room type`) and active-name uniqueness before activation (`RF20`, `HU-23`, `RN-26`, `DEC-111`, `DEC-113`).
- **FR-004**: System MUST enforce positive integer room capacity, positive 2-decimal `PEN` single base rate per room type (unique name per hotel), and non-negative integer inventory per `(roomType, stayDate)` rejecting reductions below active commitments (`RN-02`, `RN-11`, `DEC-025`, `DEC-114`).
- **FR-005**: System MUST associate lodging proposals to a concrete departure, hotel, and future 24-hour-multiple period in Peru time, automatically exposing all active room types of that hotel using shared room-night inventory across departures (`DEC-018`, `DEC-023`, `DEC-030`, `DEC-031`, `DEC-112`, `DEC-117`).
- **FR-006**: System MUST preserve existing reservations when deactivating hotels/room types/proposals or editing proposal dates, hide proposals pending date adjustment after departure rescheduling, and audit all administrative mutations (`RN-28`, `RN-30`, `DEC-026`, `DEC-032`, `DEC-086`, `DEC-087`).

### Key Entities

- **Hotel**: Lodging provider aggregate (`Name`, `NormalizedKey`, `Description`, `IsActive`, `DeletedAtUtc`, `RowVersion`).
- **HotelService**: Free-text amenity entry (`HotelId`, `Position`, `Text`).
- **RoomType**: Bookable room category (`HotelId`, `Name`, `NormalizedKey`, `Capacity`, `BaseRate` in `PEN`, `IsActive`, `DeletedAtUtc`).
- **RoomInventoryNight**: Shared per-night availability (`RoomTypeId`, `StayDate`, `QuantityTotal`, `QuantityCommitted`, `RowVersion`).
- **LodgingProposal**: Departure-linked accommodation offer (`DepartureId`, `HotelId`, `CheckInDate`, `CheckOutDate`, `IsActive`).

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: 100% of concurrent bookings targeting the last room across overlapping departures share the same `RoomInventoryNight` stock with 0 negative inventory (`RN-11`, `AC07`).
- **SC-002**: 100% of incomplete hotel activations and below-commitment inventory reductions are rejected (`DEC-025`, `DEC-111`).
- **SC-003**: 100% of hotel/room/proposal deactivations preserve existing reservations and historical lodging snapshots (`DEC-026`, `DEC-032`).

## Assumptions

- Hotel and room-type images follow `012-multimedia` (`JPG`/`PNG`/`WebP`, `≤ 5 MB`, unlimited count).
- Official partner hotels seed (`DevelopmentDataSeeder.SeedOfficialHotelsCatalogAsync`) populates baseline allied hotels on startup without overwriting manual admin updates.
