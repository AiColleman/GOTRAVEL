# Phase 0 Research: Movilidad Informativa

## Technical Decisions

### 1. Safe Decorator Caching for Public Landing Cards
- **Decision**: Wrap `MobilityRepository` with `CachedMobilityRepository` (`IMemoryCache`, 30s TTL) and invalidate via `ICacheInvalidator` on every admin create/update/activate/deactivate/image-replace operation.
- **Rationale**: Absorbs heavy landing-page traffic (`load-2000vu.js`, 0% 5xx) while keeping admin updates visible immediately.
- **Alternatives considered**: Direct DB query on every landing hit (unnecessary load for static informational cards).

### 2. Strict Single-Image Model & Scope Boundary (`DEC-038`, `DEC-048`)
- **Decision**: Store single main image metadata (`ImagePublicId`, `ImageUrl`, `ImageContentType`, `ImageSizeBytes`, `ImageVersion`) directly on `MobilityItem` and expose only `PUT /api/v1/admin/mobility/{id}/image` (no gallery endpoints, no pricing/booking fields).
- **Rationale**: Enforces `DEC-038` and `DEC-048` structurally so mobility can never accidentally drift into vehicle rentals or multi-image galleries.
- **Alternatives considered**: Reusing multi-photo gallery model (explicitly disallowed for Mobility by `DEC-048`).
