# Feature Specification: Movilidad Informativa en Landing y Administración

**Feature Branch**: `013-movilidad-informativa`

**Created**: 2026-10-22

**Status**: Implemented

**Input**: Ampliación explícita posterior del usuario `DEC-038`–`DEC-052` (no existe RF/HU original en `RF01`–`RF24`/`HU-01`–`HU-23`; origen documental: `sdd/specs/013-movilidad-informativa/spec.md` v0.3).

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Consultar sección informativa pública de Movilidad en la landing (Priority: P2)

Como visitante o cliente (`DEC-038`, `DEC-039`, `DEC-042`, `DEC-043`, `DEC-045`, `DEC-050`), quiero conocer las categorías/tipos de vehículos disponibles en DMGOTRAVEL (nombre/tipo, capacidad de pasajeros, imagen principal y características) como tarjetas informativas ordenadas alfabéticamente en la landing sin iniciar sesión y sin flujo de alquiler ni precios.

**Why this priority**: Brinda transparencia sobre la flota turística para dar confianza al viajero manteniendo estrictamente fuera de alcance reservas, tarifas o alquiler de vehículos.

**Independent Test**: Consultar `GET /api/v1/mobility` de forma anónima verificando retorno solo de categorías activas en orden alfabético A–Z, ocultamiento de la sección y enlace «Movilidad» en la landing cuando no hay registros activos, y ausencia total de precios/reservas/página individual.

**Acceptance Scenarios**:

1. **Given** al menos una categoría de movilidad activa, **When** un visitante abre la landing o consulta `GET /api/v1/mobility`, **Then** visualiza el enlace «Movilidad» junto a Tours, Paquetes y Hoteles y tarjetas ordenadas alfabéticamente mostrando nombre/tipo, capacidad de pasajeros, imagen principal y características principales, sin página individual de detalle ni botones de reserva/alquiler/precio.
2. **Given** cero registros de movilidad activos, **When** un visitante carga la landing, **Then** el sistema oculta completamente la sección «Movilidad» y su enlace de navegación sin mostrar estados vacíos ni ejemplos ficticios.

---

### User Story 2 - Administrar categorías informativas de Movilidad (Priority: P2)

Como administrador (`DEC-040`, `DEC-041`, `DEC-046`–`DEC-052`), quiero crear (en estado desactivado inicial), editar, reemplazar la única imagen principal, activar y desactivar categorías de vehículos con validación de unicidad activa y auditoría completa.

**Why this priority**: Permite mantener publicada solo la información completa y aprobada de movilidad sin exponer borradores ni perder imágenes ante fallos de carga.

**Independent Test**: Crear categoría como `admin` (nace desactivada), intentar activarla sin imagen o con capacidad `<= 0` o duplicando nombre activo (rechazado), subir imagen válida (JPG/PNG/WebP ≤ 5 MB) y activar, desactivar comprobando conservación en admin y exclusión pública, y verificar auditoría + rechazo `403` para `client`.

**Acceptance Scenarios**:

1. **Given** un administrador autenticado que crea una categoría de movilidad, **When** la guarda, **Then** se conserva inicialmente desactivada (sin publicación automática) y se registra en auditoría; no representa unidades/placas individuales sino categorías de vehículo.
2. **Given** un administrador que intenta activar una categoría de movilidad, **When** cuenta con nombre/tipo único activo (insensible a mayúsculas y espacios exteriores), capacidad entera `> 0`, características principales e imagen principal válida (`JPG`/`PNG`/`WebP` ≤ 5 MB, sin galería), **Then** se habilita públicamente y se audita; cualquier falta o duplicado activo se rechaza.
3. **Given** un fallo al cargar o reemplazar la imagen principal, **When** ocurre el error, **Then** el sistema muestra «No se pudo cargar la imagen», conserva la imagen anterior si ya existía o mantiene el registro desactivado si no tenía imagen.

---

### Edge Cases

- **Exclusiones estrictas de alcance (`DEC-038`, `DEC-042`, `DEC-046`)**: No existen reservas de vehículos, precios, disponibilidad operativa, alquiler, placas/GPS, galería de múltiples fotos ni página de detalle individual pública en V1.
- **Sin eliminación física (`DEC-040`, `DEC-041`)**: Desactivar oculta la categoría del público y la conserva administrable.
- **Autorización estricta (`RN-26`, `RS03`)**: Un cliente o visitante nunca puede crear, editar, activar o desactivar registros de movilidad.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: System MUST expose active mobility categories anonymously as landing-page informational cards ordered alphabetically by name/type (displaying name/type, passenger capacity, single main image, and key features), without prices, bookings, availability, rentals, or individual public detail pages (`DEC-038`, `DEC-039`, `DEC-042`, `DEC-046`, `DEC-050`).
- **FR-002**: System MUST display the «Movilidad» navigation link and landing section ONLY when at least one active mobility category exists, hiding both completely when zero are active (`DEC-043`, `DEC-045`).
- **FR-003**: System MUST restrict mobility creation, editing, image replacement, activation, and deactivation strictly to `admin` users (`DEC-040`, `RN-26`, `RS03`).
- **FR-004**: System MUST store newly created mobility categories initially inactive and allow activation ONLY when name/type (unique among active records ignoring case and outer spaces), integer capacity `> 0`, main features, and a single valid main image (`JPG`/`PNG`/`WebP` `≤ 5 MB`, no gallery) are present (`DEC-047`–`DEC-049`).
- **FR-005**: System MUST exclude deactivated categories from public queries while keeping them accessible for administration, and MUST preserve the previous image (or keep inactive when none exists) with message «No se pudo cargar la imagen» on upload/replace failure (`DEC-041`, `DEC-052`).
- **FR-006**: System MUST audit all applied mobility creations, edits, activations, and deactivations (`DEC-051`, `RN-28`).

### Key Entities

- **MobilityItem**: Informational vehicle category (`Id`, `PublicId`, `Name`, `NormalizedKey`, `Description`, `Type`, `Capacity`, `IsActive`, `ImagePublicId`, `ImageUrl`, `ImageContentType`, `ImageSizeBytes`, `ImageVersion`, `RowVersion`).

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: Public `/api/v1/mobility` reads achieve low latency with `0.00%` HTTP 5xx up to 2,000 concurrent VUs (`load-2000vu.js`) (`AC01`, `AC03`).
- **SC-002**: 100% of incomplete, duplicate-named, or image-less mobility activations are rejected (`DEC-047`–`DEC-049`).
- **SC-003**: 0% of deactivated categories appear in public responses, and the landing hides the section automatically when 0 active categories exist (`DEC-041`, `DEC-045`).

## Assumptions

- Single main image validation and storage reuse `012-multimedia` (`PUT /api/v1/admin/mobility/{id}/image`, `ImageSignatureValidator`).
- Public mobility listing uses the safe `IMemoryCache` Decorator (`CachedMobilityRepository`), invalidated immediately on admin writes (`ICacheInvalidator`).
