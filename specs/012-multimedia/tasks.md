---
description: "Task list for implemented feature 012-multimedia"
---

# Tasks: Gestión, Validación y Publicación de Multimedia

**Input**: Design documents from `/specs/012-multimedia/`
**Prerequisites**: plan.md, spec.md, research.md, data-model.md, contracts/api-contract.md

## Phase 1: Setup & Foundational

- [x] T001 Model `MediaAsset` entity and `IMediaRepository` / `IMediaStorage` ports in src/DMGoTravel.Domain/Modules/Catalog/MediaAsset.cs and src/DMGoTravel.Application/Common/Interfaces/IMediaRepository.cs
- [x] T002 [P] Implement `ImageSignatureValidator` (JPG/PNG/WebP magic bytes + 5 MB inclusive check) in src/DMGoTravel.Application/Features/Media/ImageSignatureValidator.cs
- [x] T003 [P] Implement `LocalSandboxMediaStorage` and `MediaRepository` in src/DMGoTravel.Infrastructure/Integrations/LocalSandboxMediaStorage.cs and src/DMGoTravel.Infrastructure/Persistence/Repositories/MediaRepository.cs

---

## Phase 2: User Story 1 - Carga, reemplazo y retirada validada (Priority: P2) 🎯 MVP

**Goal**: Allow `admin` upload, replacement, and safe removal of images across offers, hotels, room types, and mobility preserving previous images on failure.

**Independent Test**: Run `Phase6DomainTests` and `Phase6IntegrationsTests`.

- [x] T004 [US1] Implement `MediaHandlers` enforcing magic-byte validation, consumer cardinality, active main-image replacement (`DEC-195`), cache invalidation, and fail-closed auditing in src/DMGoTravel.Application/Features/Media/MediaHandlers.cs
- [x] T005 [US1] Configure 10 MB multipart `FormOptions` and expose consumer upload/replace/delete routes in src/DMGoTravel.Api/Program.cs and src/DMGoTravel.Api/Endpoints/MediaEndpoints.cs

---

## Phase 3: User Story 2 - Lectura pública publicada y vista previa admin (Priority: P2)

**Goal**: Isolate unpublished draft previews to `admin` and serve published images publicly with `Cross-Origin-Resource-Policy: cross-origin` retaining link read after deactivation.

**Independent Test**: Run `Phase6IntegrationsTests` media publication tests.

- [x] T006 [US2] Expose `GET /api/v1/media/{assetId:guid}` (published only) and `GET /api/v1/admin/media/{assetId:guid}` (admin preview) with CORP header policy in src/DMGoTravel.Api/Endpoints/MediaEndpoints.cs and src/DMGoTravel.Api/Program.cs
- [x] T007 [P] [US2] Build admin image upload/replacement UI and verify media domain/integration suites in frontend-peru-premium/src/pages/admin/AdminCommercialAndGovernance.tsx, tests/DMGoTravel.Domain.Tests/Phase6DomainTests.cs, and tests/DMGoTravel.Api.IntegrationTests/Phase6IntegrationsTests.cs

---

## Dependencies & Execution Order

- **Phase 1 (Foundational)** → **US1 (P2)** → **US2 (P2)**.
- All 7 tasks are verified implemented in the current codebase (`7/7` complete).
