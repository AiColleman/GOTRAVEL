# Feature Specification: Gestión, Validación y Publicación de Multimedia

**Feature Branch**: `012-multimedia`

**Created**: 2026-11-02

**Status**: Implemented

**Input**: Requisito de sistema `RF24`, restricciones `RS10`, `RC16`, historias relacionadas `HU-02`, `HU-14`, `HU-15`, `HU-21`, `HU-23` y ampliación `013-movilidad-informativa`, decisiones `DEC-048`, `DEC-052`, `DEC-083`, `DEC-084`, `DEC-107`, `DEC-110`, `DEC-116`, `DEC-194`, `DEC-195`, `DEC-197`, `DEC-199` (origen documental: `docs/01-analisis-de-sistema/` y `sdd/specs/012-multimedia/spec.md` v0.1).

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Cargar, validar y asociar imágenes de Catálogo, Hoteles, Habitaciones y Movilidad (Priority: P2)

Como administrador (`RF24`, `HU-14`, `HU-23`), quiero cargar, reemplazar y retirar imágenes para tours/paquetes, hoteles, tipos de habitación y movilidad con validación estricta de formato real (JPG/PNG/WebP) y tamaño máximo inclusivo de 5 MB, sin perder imágenes previas ante un fallo ni dejar servicios activos sin su imagen obligatoria.

**Why this priority**: Protege el sistema contra archivos maliciosos o corruptos (`RS10`) y garantiza coherencia visual en todo el catálogo sin romper referencias activas.

**Independent Test**: Subir imágenes válidas (JPG/PNG/WebP ≤ 5 MB) y archivos falsificados/excedidos (> 5 MB o magic bytes inválidos) sobre ofertas, hoteles, tipos de habitación y movilidad; verificar rechazo antes de almacenamiento, conservación de imágenes previas ante fallo («No se pudo cargar la imagen») y sustitución obligatoria al retirar imagen principal de un recurso activo.

**Acceptance Scenarios**:

1. **Given** un administrador autenticado que sube una imagen JPG, PNG o WebP con firma binaria válida y tamaño `≤ 5 MB` (5 MB exactos permitidos), **When** la asocia a una oferta (`006`), hotel o tipo de habitación (`007`), o como única imagen principal de movilidad (`013`), **Then** el sistema valida tipo real y tamaño antes de almacenarla, persiste el registro `MediaAsset` y audita el cambio.
2. **Given** un archivo cuyo contenido binario real no corresponde a JPG/PNG/WebP o supera 5 MB, **When** se intenta cargar o reemplazar, **Then** el sistema rechaza el archivo antes de guardarlo, responde «No se pudo cargar la imagen» y conserva intactas las imágenes anteriores del recurso.
3. **Given** una oferta u hotel activo cuya imagen principal se intenta retirar, **When** el administrador solicita retirarla sin indicar simultáneamente una sustituta válida, **Then** el sistema rechaza la retirada manteniendo la imagen principal vigente (y nunca desactiva automáticamente el servicio).

---

### User Story 2 - Control de lectura pública de imágenes publicadas y vista previa administrativa (Priority: P2)

Como visitante o administrador (`DEC-194`, `RF-9`–`RF-11`), necesito que las imágenes publicadas sean legibles públicamente de solo lectura (incluso conservando lectura por enlace conocido si el servicio se desactiva mientras el archivo exista), mientras las imágenes de borrador nunca publicadas permanecen restringidas únicamente a administradores autenticados.

**Why this priority**: Aísla borradores no publicados (`AC05`) y evita romper enlaces de imágenes ya publicadas sin re-exponer ofertas desactivadas en el catálogo.

**Independent Test**: Consultar `GET /api/v1/media/{assetId}` con un activo en borrador (rechazado `404`/`403` públicamente), consultarlo mediante `GET /api/v1/admin/media/{assetId}` como `admin` (`200 OK`), publicar la entidad y comprobar acceso público `200 OK` con cabecera `Cross-Origin-Resource-Policy: cross-origin` que se conserva tras desactivar sin volver visible la entidad en el catálogo.

**Acceptance Scenarios**:

1. **Given** una imagen asociada a un borrador que nunca ha sido publicado, **When** un visitante anónimo intenta leerla en el endpoint público, **Then** el sistema deniega la lectura; solo un administrador autenticado puede previsualizarla.
2. **Given** una imagen que ya fue publicada y cuya oferta/hotel/movilidad luego se desactiva, **When** alguien accede mediante su enlace público conocido mientras el archivo se conserve, **Then** la imagen sigue legible sin volver a publicar ni exponer metadatos administrativos del servicio desactivado.

---

### Edge Cases

- **Sin límite comercial de cantidad en Catálogo/Hoteles/Habitaciones (`DEC-107`, `DEC-110`, `DEC-116`)**: Tours, paquetes, hoteles y tipos de habitación admiten imagen principal + galería sin tope comercial fijo; las fotos de tipos de habitación son opcionales.
- **Movilidad con imagen única (`DEC-048`)**: Cada categoría de movilidad admite exactamente una imagen principal (sin galería).
- **Retirada sin borrado físico prematuro (`RF-21`, `RF-22`)**: Un archivo con referencias vigentes o protegidas nunca se elimina físicamente.
- **Fallo multimedia aislado (`AC02`)**: Un fallo del almacenamiento multimedia nunca altera reservas, pagos ni estados comerciales.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: System MUST restrict all image upload, replace, and delete operations strictly to authenticated `admin` users (`RF24`, `RN-26`, `RS03`).
- **FR-002**: System MUST validate extension, declared content type, real binary signature (magic bytes for `JPG`, `PNG`, `WebP`), and inclusive `5 MB` file-size limit prior to storing any uploaded image (`RS10`, `DEC-048`, `DEC-083`, `DEC-110`).
- **FR-003**: System MUST enforce consumer-specific cardinality rules: main + unlimited gallery for tours/packages (`≥1` required when active), hotels (`≥1` required when active), and room types (optional); single main image only (no gallery) for mobility (`DEC-048`, `DEC-107`, `DEC-110`, `DEC-116`).
- **FR-004**: System MUST require selecting a valid replacement main image in the same operation before removing the main image of an active offer or hotel, preserving previous images on any upload/replace failure with message «No se pudo cargar la imagen» (`DEC-052`, `DEC-084`, `DEC-195`).
- **FR-005**: System MUST restrict unpublished draft image previews to `admin` users and allow read-only public access to published images (retaining known-link read after consumer deactivation without republishing the consumer) (`DEC-194`).
- **FR-006**: System MUST prevent physical deletion of referenced assets, audit all applied media changes without storing credentials or secret upload URLs, and keep public catalog media isolated from private reports/exports (`RN-28`, `AC04`, `AC05`).

### Key Entities

- **MediaAsset**: Persisted image metadata (`Id`, `PublicId`, `ObjectKey`, `Url`, `ContentType`, `FileSizeBytes`, `Role`: `"main"`/`"gallery"`, `Position`, `IsPublished`, `OfferId`, `HotelId`, `RoomTypeId`, `MobilityItemId`).

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: 100% of spoofed-extension, invalid magic-byte, or `> 5 MB` uploads are rejected before storage (`RS10`, `AC04`).
- **SC-002**: 100% of unpublished draft assets are inaccessible via anonymous public media endpoints (`AC05`).
- **SC-003**: 100% of failed replacements leave prior valid consumer images intact (`DEC-052`, `DEC-084`).

## Assumptions

- Storage access is abstracted behind `IMediaStorage`, currently implemented via `LocalSandboxMediaStorage` for local/test execution and designed to plug into private Amazon S3 (`S3MediaStorage`, `RC16`, `ADR-020`, replacing `ADR-006`) upon AWS provisioning (`specs/015-aws-deployment`) without altering domain or application logic.
- `Program.cs` sets `MultipartBodyLengthLimit = 10 MB` so the application layer can cleanly detect `> 5 MB` payloads and return uniform `413 Payload Too Large` `ProblemDetails` responses.
