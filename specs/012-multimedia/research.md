# Phase 0 Research: Multimedia

## Technical Decisions

### 1. Pre-Storage Magic-Byte Validation (`RS10`)
- **Decision**: Inspect exact binary headers in `ImageSignatureValidator.cs` (`FF D8 FF` for JPEG, `89 50 4E 47 0D 0A 1A 0A` for PNG, `RIFF....WEBP` for WebP) alongside exact `<= 5_242_880` bytes (5 MB inclusive) before calling `IMediaStorage.SaveAsync`.
- **Rationale**: Prevents spoofed file extensions or polyglot uploads from reaching storage (`RS10`, `AC04`).
- **Alternatives considered**: Trusting `Content-Type` header or filename extension alone (trivially bypassed).

### 2. Draft Isolation & Post-Deactivation Known-Link Read (`DEC-194`)
- **Decision**: Track `MediaAsset.IsPublished` independently of consumer current active flag (flipped `true` when consumer is published and retained on deactivation); serve `/api/v1/media/{assetId}` only when `IsPublished == true`, and restrict unpublished drafts to `admin` via `/api/v1/admin/media/{assetId}`.
- **Rationale**: Prevents anonymous access to unpublished drafts while preserving published image links without re-exposing deactivated services in catalog listings.
- **Alternatives considered**: Serving all stored assets publicly by unguessable GUID (violates `DEC-194` & `AC05`).
