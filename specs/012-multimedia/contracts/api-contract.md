# API Contract: Multimedia

**OpenAPI Source**: `sdd/diseno/openapi/dmgo-api-v1.yaml`
**Implementation**: `src/DMGoTravel.Api/Endpoints/MediaEndpoints.cs`

## Read Endpoints

| Method | Route | Auth / Role | Purpose |
|---|---|---|---|
| `GET` | `/api/v1/media/{assetId:guid}` | Anonymous | Stream published image (`Cross-Origin-Resource-Policy: cross-origin`); rejects unpublished drafts |
| `GET` | `/api/v1/admin/media/{assetId:guid}` | Bearer JWT (`admin`) | Preview published or unpublished draft image |

## Admin Mutation Endpoints (`Bearer JWT`, role `admin`)

| Method | Route | Purpose |
|---|---|---|
| `POST` / `PUT` / `DELETE` | `/api/v1/admin/catalog/{type}/{id:guid}/images[/{imageId:guid}]` | Upload, replace, or remove offer main/gallery image (`DEC-195` swap enforced) |
| `POST` / `PUT` / `DELETE` | `/api/v1/admin/hotels/{id:guid}/images[/{imageId:guid}]` | Upload, replace, or remove hotel main/gallery image |
| `POST` / `PUT` / `DELETE` | `/api/v1/admin/hotels/{id:guid}/room-types/{roomTypeId:guid}/images[/{imageId:guid}]` | Upload, replace, or remove optional room-type image |
| `PUT` | `/api/v1/admin/mobility/{id:guid}/image` | Upload/replace single main image for mobility category (no gallery) |

## Error Contracts (`application/problem+json`)

- `413 Payload Too Large`: File exceeds 5 MB inclusive limit.
- `415 Unsupported Media Type`: Invalid magic bytes or format other than JPG/PNG/WebP.
- `409 Conflict`: Removing main/last required image of active offer/hotel without replacement.
