---
description: "Actionable task list for deploying DMGOTRAVEL to AWS us-east-2 (ADR-020) while preserving 001–014 business logic"
---

# Tasks: Despliegue productivo en AWS (us-east-2)

**Input**: Design documents from `/specs/015-aws-deployment/`

**Prerequisites**: `plan.md`, `spec.md`, `research.md`, `data-model.md`, `contracts/runtime-config-contract.md`, `contracts/edge-routing-contract.md`, `contracts/cicd-deploy-contract.md`, `quickstart.md`

**Tests**: Se incluyen pruebas unitarias del adaptador S3, regla de arquitectura, validación estática de Terraform y verificaciones post-despliegue.

**Organization**: Tareas agrupadas por historia de usuario (`US1`–`US5`) tras las fases de preparación y fundación.

## Format: `[ID] [P?] [Story] Description`

- **[P]**: Puede ejecutarse en paralelo (archivos distintos, sin dependencias)
- **[Story]**: Historia a la que pertenece (`US1`…`US5`)
- Todas las tareas incluyen rutas exactas

---

## Phase 1: Setup (Gobierno, documentación y bootstrap)

**Purpose**: Dejar registradas las decisiones y preparar la cuenta AWS y el estado de Terraform.

- [x] T001 Registrar `ADR-020` y marcar ADR-004/006/012/013/014 como *Superseded* en docs/01-analisis-de-sistema/07-desiciones-arquitectonicas.md
- [x] T002 Enmendar la constitución a `v1.2.0` (topología AWS) en .specify/memory/constitution.md
- [x] T003 [P] Reescribir docs/02-arquitectura/arquitectura-de-despliegue.md y añadir img/DMGOTRAVEL-despliegue-aws.jpg
- [x] T004 [P] Actualizar `RC11`, `RC16`, `RC18`–`RC20` en docs/01-analisis-de-sistema/05-restricciones.md
- [x] T005 [P] Actualizar diagrama de contenedores (Render/Vercel/Supabase/R2 → AWS) en docs/04-modelo-C4/Nivel2-DiagramadeContenedores.md y docs/04-modelo-C4/Nivel1-DiagramadeContextodelSistema.md
- [ ] T006 Bootstrap manual de cuenta: MFA, rol administrador, AWS Budgets (quickstart §0–§1)
- [x] T007 Crear infra/terraform/bootstrap/main.tf (bucket de estado `dmgotravel-tfstate-<account>`, versionado, cifrado, BPA) y aplicarlo
- [x] T008 [P] Crear esqueleto infra/terraform/envs/production/{backend.tf,providers.tf,variables.tf,main.tf,outputs.tf,production.tfvars.example} con proveedores `aws` (us-east-2) y `aws.us_east_1` y etiquetas por defecto (`Project`, `Environment`, `ManagedBy`)
- [x] T009 [P] Añadir `infra/terraform/**/.terraform/`, `*.tfstate*`, `*.tfvars` (excepto `.example`), `tfplan` a .gitignore

---

## Phase 2: Foundational (Código de aplicación y red base)

**Purpose**: Cambios mínimos de código y la red sobre la que se apoyan todas las historias.

**⚠️ CRITICAL**: Ninguna historia se despliega hasta completar esta fase.

### Código

- [x] T010 Añadir `AWSSDK.S3` y `AWSSDK.Extensions.NETCore.Setup` solo a src/DMGoTravel.Infrastructure/DMGoTravel.Infrastructure.csproj
- [x] T011 [P] Añadir regla "Domain y Application no referencian `Amazon.*`" en tests/DMGoTravel.ArchitectureTests/CleanArchitectureTests.cs
- [x] T012 [P] Ajustar `ForwardedHeadersOptions.ForwardLimit = 2` y actualizar comentario (CloudFront → ALB) en src/DMGoTravel.Api/Program.cs (research R13)
- [x] T013 [P] Añadir secciones `Media` (`Provider=Local`) y `S3Media` (`BucketName`, `Region=us-east-2`, `KeyPrefix=media/`) en src/DMGoTravel.Api/appsettings.json
- [x] T014 [P] Documentar sección AWS (`Media__Provider`, `S3Media__*`, `AuthCookies__SameSite=Lax`, eliminar `R2__*` como obsoletas) en .env.example
- [x] T015 [P] Crear frontend-peru-premium/.env.production con `VITE_API_BASE_URL=` (vacío, same-origin)

### Red

- [x] T016 Crear infra/terraform/modules/network (VPC `10.20.0.0/16`, 6 subredes, IGW, NAT, tablas de rutas, endpoint S3, SGs `alb`/`ec2`/`rds` según data-model.md)
- [x] T017 Añadir job `terraform` (fmt -check, validate con `-backend=false`, tflint, checkov) sin credenciales en .github/workflows/ci.yml

**Checkpoint**: `dotnet test` verde en las tres suites; `terraform validate` verde.

---

## Phase 3: User Story 2 - Backend y base de datos gestionados (Priority: P1) 🎯 MVP

**Goal**: Contenedor del monolito corriendo en EC2 privada contra RDS privado con secretos de Secrets Manager.

**Independent Test**: `/health` 200 desde la instancia con `postgres=healthy`, `Memory`, `InProcess`; RDS inaccesible desde Internet.

- [x] T018 [US2] Crear infra/terraform/modules/data (KMS, DB subnet group, parameter group `postgres16` con `rds.force_ssl=1`, RDS `db.t4g.micro` con `manage_master_user_password`, backups 7 días, deletion protection)
- [x] T019 [P] [US2] Crear infra/terraform/modules/secrets (secreto `dmgotravel/prod/api` sin valor, KMS)
- [x] T020 [P] [US2] Crear infra/terraform/modules/cicd: repositorio ECR `dmgotravel-api` (IMMUTABLE, scan on push, lifecycle 20)
- [x] T021 [US2] Crear infra/terraform/modules/compute: rol/instance profile EC2 (políticas de cicd-deploy-contract.md §5.4), instancia EC2 AL2023 `t3.small` con IMDSv2 hop 2, EBS cifrado, sin key pair, tag `Role=dmgotravel-api`
- [x] T022 [P] [US2] Crear deploy/ec2/user-data.sh (Docker, jq, postgresql16 client, `/opt/dmgotravel/config` desde variables Terraform, `/run/dmgotravel` tmpfs, habilitar docker)
- [x] T023 [US2] Crear deploy/ec2/deploy.sh según cicd-deploy-contract.md §4 (validación de SHA, login ECR, env-file desde Secrets Manager con `umask 077`, swap, health 120 s, rollback automático, prune)
- [x] T024 [US2] Aplicar módulos network/data/secrets/cicd/compute; crear BD y rol `dmgotravel_app` (quickstart §4); cargar secreto (quickstart §5)
- [x] T025 [US2] Primer despliegue manual: build/push de imagen y `deploy.sh <sha>` por SSM; verificar migraciones, `AdminBootstrap` y `/health`
- [x] T026 [US2] Verificar escenario 5 (reemplazar contenedor, refresh token sigue válido) y escenario 2 (conexión externa a RDS rechazada)

**Checkpoint**: Backend operativo en la VPC.

---

## Phase 4: User Story 1 - Acceso público por un único dominio HTTPS (Priority: P1)

**Goal**: CloudFront + WAF sirviendo SPA y API bajo el mismo dominio; ALB y buckets cerrados al público.

**Independent Test**: Navegación del SPA con recarga en ruta profunda, `/health` y `/api/v1/...` vía dominio, `404` de API intacto, acceso directo a S3/ALB denegado.

- [x] T027 [P] [US1] Crear infra/terraform/modules/storage: bucket frontend (BPA, versionado, policy OAC con `AWS:SourceArn`), bucket multimedia (BPA, versionado, deny no-TLS), bucket logs opcional
- [x] T028 [US1] Añadir a modules/compute: ACM us-east-2 `origin-api.<dominio>`, ALB, target group `/health`, listener 80→443, listener 443 con regla `X-Origin-Verify` y default 403 (edge-routing-contract.md §6)
- [x] T029 [P] [US1] Crear infra/terraform/cloudfront-functions/spa-rewrite.js y www-redirect.js (research R3)
- [x] T030 [US1] Crear infra/terraform/modules/edge: zona Route 53, ACM us-east-1, OAC, distribución con orígenes y comportamientos de edge-routing-contract.md §1–§2, response headers policy §3, registros Alias apex/www/origin-api
- [x] T031 [US1] Añadir WAF Web ACL (scope CLOUDFRONT, us-east-1) con reglas de edge-routing-contract.md §5 en modo `Count`
- [x] T032 [US1] Publicar manualmente el primer build del frontend con las cabeceras de caché de §4 e invalidar `/index.html`
- [x] T033 [US1] Verificar escenarios 1–5 de US1 y SC-002 (quickstart §11)

**Checkpoint**: Producción accesible por `https://<dominio>` (o por el dominio de CloudFront antes del corte).

---

## Phase 5: User Story 3 - Multimedia durable en S3 (Priority: P2)

**Goal**: Imágenes en bucket privado vía `S3MediaStorage`, sobreviviendo a reemplazos.

**Independent Test**: Subir imagen, reemplazar contenedor, `GET /api/v1/media/{id}` sigue respondiendo; bucket devuelve 403 anónimo.

- [x] T034 [P] [US3] Crear src/DMGoTravel.Infrastructure/Integrations/S3MediaOptions.cs (`BucketName`, `Region`, `KeyPrefix`)
- [x] T035 [US3] Crear src/DMGoTravel.Infrastructure/Integrations/S3MediaStorage.cs implementando `IMediaStorage` sobre `IAmazonS3` (validación de clave igual a `LocalSandboxMediaStorage`, `NoSuchKey`→`null`, `DeleteObject` idempotente, `ContentType` en metadatos) — data-model.md "Mapeo IMediaStorage → S3"
- [x] T036 [US3] Registrar `Media:Provider = Local | S3` en src/DMGoTravel.Infrastructure/DependencyInjection.cs (reemplaza el registro fijo de `LocalSandboxMediaStorage`), `AddAWSService<IAmazonS3>()` y guarda de arranque si falta `S3Media:BucketName`
- [x] T037 [P] [US3] Crear tests/DMGoTravel.Api.IntegrationTests/S3MediaStorageTests.cs con doble de `IAmazonS3` (save/read/delete, clave inválida, objeto inexistente)
- [x] T038 [US3] Desplegar con `Media__Provider=S3` y verificar escenarios 1–4 de US3 y SC-006

---

## Phase 6: User Story 4 - Entrega continua segura y reversible (Priority: P2)

**Goal**: `main` → producción automáticamente con OIDC, y rollback por SHA.

**Independent Test**: Merge a `main` despliega el SHA; `workflow_dispatch` con SHA anterior hace rollback.

- [x] T039 [US4] Añadir a modules/cicd el OIDC provider de GitHub y el rol `dmgotravel-prod-gha-deploy` (trust y permisos de cicd-deploy-contract.md §5.1–§5.3)
- [x] T040 [US4] Crear .github/workflows/deploy-aws.yml según cicd-deploy-contract.md §1–§3 (workflow_run + workflow_dispatch, concurrency, environment production, OIDC, ECR, S3 sync, invalidación, SSM send-command con espera, smoke tests, step summary)
- [x] T041 [US4] Configurar environment `production` y variables en GitHub (quickstart §6)
- [x] T042 [US4] Verificar escenarios 1–5 de US4 (incluido fallo provocado de `/health` → rollback automático) y SC-004
- [x] T043 [P] [US4] Añadir sección "Despliegue en AWS" con enlaces a quickstart y contratos en README.md

---

## Phase 7: User Story 5 - Observabilidad y alertas (Priority: P3)

**Goal**: Logs centralizados y alarmas por correo.

**Independent Test**: Error visible en CloudWatch; alerta al detener el contenedor.

- [x] T044 [US5] Crear infra/terraform/modules/observability (log group 30 días, SNS + email, alarmas de data-model.md)
- [x] T045 [US5] Verificar escenarios 1–3 de US5 y SC-007

---

## Phase 8: Polish & Corte a producción

- [ ] T046 Migrar datos y multimedia existentes si aplica (quickstart §8)
- [ ] T047 Actualizar webhooks Culqi/Resend, dominio Resend y redirect Google OAuth (edge-routing-contract.md §7, quickstart §9)
- [ ] T048 Corte de DNS y pruebas de aceptación E2E (SC-008)
- [x] T049 [P] Ejecutar k6 `tests/k6/baseline-ac01.js` contra el dominio (SC-003) y registrar evidencia en docs/05-validacion-sprint2/ (o nueva carpeta de validación)
- [x] T050 [P] Escaneo de secretos `gitleaks` + `trivy` (SC-005)
- [ ] T051 Pasar WAF de `Count` a `Block` tras 1 semana de observación
- [ ] T052 Desmantelar Render/Vercel/Supabase/R2 tras 2 semanas estables y backup final
- [ ] T053 Ejecutar `/speckit-converge` y marcar la feature como `Implemented` en specs/README.md

---

## Dependencies & Execution Order

```mermaid
flowchart LR
    P1["Phase 1 Setup"] --> P2["Phase 2 Foundational"]
    P2 --> US2["US2 Backend + RDS (MVP)"]
    US2 --> US1["US1 Dominio HTTPS"]
    US2 --> US3["US3 Multimedia S3"]
    US1 --> US4["US4 CI/CD"]
    US3 --> US4
    US2 --> US5["US5 Observabilidad"]
    US4 --> P8["Phase 8 Corte"]
    US5 --> P8
```

- T034–T037 (código S3) pueden desarrollarse en paralelo con Phase 3–4, ya que no requieren AWS.
- T044 (observabilidad) puede aplicarse junto con T021 para tener logs desde el primer despliegue (recomendado).

## Implementation Strategy

1. **MVP**: Phase 1 → Phase 2 → US2 → US1 (producción accesible con despliegue manual).
2. **Incremento 2**: US3 (multimedia durable) — necesario antes de que los administradores carguen contenido real.
3. **Incremento 3**: US4 + US5 (automatización y operación).
4. **Corte**: Phase 8.
