# Implementation Plan: Despliegue productivo en AWS (us-east-2 + Edge us-east-1)

**Branch**: `015-aws-deployment` | **Date**: 2026-12-10 | **Spec**: [spec.md](spec.md)

**Input**: Feature specification from `/specs/015-aws-deployment/spec.md`

## Summary

Despliega el Monolito Modular DMGOTRAVEL en **AWS `us-east-2`** (región operativa por SCP organizacional, portable vía `var.aws_region`) + **`us-east-1`** para CloudFront/WAF/ACM siguiendo [ADR-020](../../docs/01-analisis-de-sistema/07-desiciones-arquitectonicas.md): Route 53 → CloudFront + WAF → (S3 frontend privado con OAC | ALB HTTPS → EC2 con un contenedor Docker ASP.NET Core 10 en `:8080`) → RDS PostgreSQL 16 privado, S3 multimedia privado, Secrets Manager y CloudWatch; entrega continua con GitHub Actions (OIDC) → ECR (tag = SHA) → Systems Manager. Los cambios de código se limitan a **un adaptador `S3MediaStorage`** detrás del puerto existente `IMediaStorage`, al ajuste de `ForwardedHeaders` para dos saltos de proxy y a la configuración; el resto es infraestructura como código (Terraform), scripts de despliegue y un workflow nuevo. Redis y RabbitMQ quedan en modo `Memory`/`InProcess`.

## Technical Context

**Language/Version**: C# / .NET 10 (backend), TypeScript 5.8 + React 19 + Vite 6 (frontend, sin cambios de código), HCL Terraform ≥ 1.9, Bash (scripts en EC2), YAML (GitHub Actions)

**Primary Dependencies**:
- Existentes: ASP.NET Core Minimal API, EF Core 10 + Npgsql 10, MediatR, FluentValidation
- Nuevas (solo `DMGoTravel.Infrastructure.csproj`): `AWSSDK.S3` (3.7.x / 4.x), `AWSSDK.Extensions.NETCore.Setup`
- Terraform provider `hashicorp/aws` ≥ 5.x
- GitHub Actions: `aws-actions/configure-aws-credentials@v4`, `aws-actions/amazon-ecr-login@v2`

**Storage**: Amazon RDS for PostgreSQL 16 (fuente de verdad), Amazon S3 (frontend estático y multimedia)

**Testing**: xUnit v3 existentes + nuevas pruebas unitarias de `S3MediaStorage` (contra un doble de `IAmazonS3`) y prueba de integración opcional contra LocalStack/MinIO; `terraform validate` + `tflint` + `checkov` en CI; k6 (`tests/k6/baseline-ac01.js`) contra el dominio productivo; smoke tests `curl` post-despliegue.

**Target Platform**: Amazon EC2 (Amazon Linux 2023, x86_64) con Docker; navegador moderno vía CloudFront

**Project Type**: Evolución de infraestructura y despliegue del monolito modular (web app: backend + SPA)

**Performance Goals**: `p95 ≤ 500 ms` en lecturas públicas desde Lima; despliegue ≤ 15 min; *rollback* ≤ 5 min

**Constraints**: Cero cambios de reglas de negocio y contratos `/api/v1`; cero secretos en Git/imagen/GitHub; sin SSH público; `Domain` y `Application` sin referencias a AWS SDK (verificado por `CleanArchitectureTests`)

**Scale/Scope**: 1 instancia EC2, 1 RDS, 1 distribución CloudFront, 2 buckets, ~60 recursos Terraform; toca `DMGoTravel.Infrastructure` (adaptador + DI), `DMGoTravel.Api` (`Program.cs`, `appsettings.json`), `.github/workflows/`, `infra/`, `deploy/`, `frontend-peru-premium/.env.production`, documentación

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.* Evaluado contra Constitución **v1.2.0**.

- **I. Modular Monolith & Clean Architecture**: PASS — Un único contenedor desplegable; `AWSSDK.*` solo en `DMGoTravel.Infrastructure`; `S3MediaStorage` implementa el puerto `IMediaStorage` existente; se añade regla en `CleanArchitectureTests` para prohibir `Amazon.*` en `Domain`/`Application`. Sin ECS/EKS/microservicios/API Gateway.
- **II. Backend Financial Authority & Historical Integrity**: PASS — Sin cambios en cálculo de precios ni *snapshots*.
- **III. Transactional Concurrency & Zero Overselling**: PASS — PostgreSQL (RDS) sigue siendo la única fuente de verdad con `IUnitOfWork` y `RowVersion`; caché `Memory` limitada a lecturas descriptivas (`RP06`). Una sola instancia evita invalidaciones multi-instancia en v1.
- **IV. Payment-Verified Lifecycle & Idempotency**: PASS — Webhooks Culqi/Resend con validación de firma e idempotencia intactas; solo cambia la URL pública. Workers `InProcess` idempotentes.
- **V. Security, Resource Isolation & Append-Only Audit**: PASS — Defensa en profundidad (WAF, OAC, SG encadenados, RDS privado, IMDSv2, cifrado KMS, sin SSH, IAM mínimo privilegio, Secrets Manager). Multimedia sigue validando *magic bytes* antes de llegar a S3.
- **VI. Decoupled Reliability & Outbox Delivery**: PASS — Outbox en PostgreSQL con `InProcess`; fallos de Resend/S3 no revierten pagos confirmados.
- **VII. Testability & Spec-Driven Traceability**: PASS — Suites existentes intactas y ejecutables sin AWS (`Media:Provider=Local` por defecto); nuevas pruebas de `S3MediaStorage` sin credenciales reales; trazabilidad a `ADR-020`, `AC01`, `AC02`, `AC04`, `AC05`, `AC09`, `AC11`, `RS02`.

## Project Structure

### Documentation (this feature)

```text
specs/015-aws-deployment/
├── spec.md
├── plan.md
├── research.md
├── data-model.md                    # Modelo de recursos de infraestructura
├── quickstart.md                    # Runbook: bootstrap, primer despliegue, corte DNS, rollback
├── contracts/
│   ├── runtime-config-contract.md   # Variables de entorno / secretos del contenedor
│   ├── edge-routing-contract.md     # Comportamientos CloudFront, WAF, cabeceras
│   └── cicd-deploy-contract.md      # Workflow, rol OIDC, deploy.sh, permisos IAM
├── checklists/
│   └── requirements.md
└── tasks.md
```

### Source Code (repository root — adiciones planificadas)

```text
docs/
├── 01-analisis-de-sistema/
│   ├── 05-restricciones.md               # RC11, RC16, RC18–RC20 actualizadas a AWS
│   └── 07-desiciones-arquitectonicas.md  # ADR-020 (hecho)
└── 02-arquitectura/arquitectura-de-despliegue.md   # Reescrito para AWS (hecho)

infra/terraform/
├── bootstrap/                  # Bucket de estado remoto (aplicación manual única)
├── modules/
│   ├── network/                # VPC, subredes, IGW, NAT, rutas, endpoint S3, SGs
│   ├── edge/                   # ACM us-east-1, CloudFront, OAC, CF Function, WAF, Route 53
│   ├── compute/                # ALB, TG, listeners, ACM us-east-2, EC2, rol/instance profile
│   ├── data/                   # KMS, RDS, subnet group, parameter group
│   ├── storage/                # Buckets frontend, multimedia, logs
│   ├── secrets/                # Secreto dmgotravel/prod/api (sin valores)
│   ├── observability/          # Log group, SNS, alarmas
│   └── cicd/                   # ECR, OIDC provider, rol gha-deploy
├── envs/production/            # main.tf, variables.tf, production.tfvars, backend.tf, outputs.tf
└── cloudfront-functions/spa-rewrite.js

deploy/ec2/
├── user-data.sh                # Instala Docker, jq; crea /opt/dmgotravel y /run/dmgotravel
└── deploy.sh                   # pull, env desde Secrets Manager, swap, health, rollback

.github/workflows/
├── ci.yml                      # + job terraform fmt/validate/tflint (sin credenciales)
└── deploy-aws.yml              # NUEVO: OIDC → ECR → S3/CloudFront → SSM

src/
├── DMGoTravel.Infrastructure/
│   ├── DMGoTravel.Infrastructure.csproj          # + AWSSDK.S3, AWSSDK.Extensions.NETCore.Setup
│   ├── DependencyInjection.cs                    # Media:Provider Local | S3
│   └── Integrations/
│       ├── S3MediaOptions.cs                     # NUEVO
│       └── S3MediaStorage.cs                     # NUEVO: IMediaStorage sobre IAmazonS3
└── DMGoTravel.Api/
    ├── Program.cs                                # ForwardLimit = 2
    └── appsettings.json                          # Media:Provider=Local, S3Media:* por defecto

frontend-peru-premium/.env.production             # VITE_API_BASE_URL= (vacío, same-origin)

tests/
├── DMGoTravel.ArchitectureTests/CleanArchitectureTests.cs   # Prohibir Amazon.* en Domain/Application
└── DMGoTravel.Api.IntegrationTests/S3MediaStorageTests.cs   # NUEVO (doble de IAmazonS3)

.env.example                                       # Sección AWS (Media__Provider, S3Media__*)
README.md                                          # Sección "Despliegue en AWS"
```

**Structure Decision**: La infraestructura vive en `infra/terraform` (declarativa, revisable en PR) y los scripts de host en `deploy/ec2`, separados del código de la solución .NET. El único código de aplicación nuevo es un adaptador de Infrastructure detrás de un puerto existente, preservando Clean Architecture y todas las features `001`–`014`.

## Implementation Phases

| Fase | Contenido | Resultado verificable |
|---|---|---|
| 0. Bootstrap | Cuenta, IAM admin con MFA, presupuesto/alerta de costes, bucket de estado Terraform, zona Route 53 y delegación NS | `terraform init` con backend remoto |
| 1. Código | `S3MediaStorage`, DI, `ForwardLimit`, arch tests, `.env.production` | Suites verdes; pruebas S3 verdes sin AWS |
| 2. Red y datos | `network`, `data`, `storage`, `secrets` | RDS disponible y privado; buckets privados |
| 3. Cómputo | `compute`, `cicd`, `observability`; user-data | EC2 registrada en SSM; ECR listo |
| 4. Borde | `edge` (ACM, CloudFront, WAF, Route 53) | `https://<dominio>` sirve el SPA |
| 5. Pipeline | `deploy-aws.yml`, `deploy.sh` | Push a `main` despliega; *rollback* probado |
| 6. Corte | Secretos reales, webhooks, Google OAuth, migración de datos si aplica, DNS | SC-001…SC-008 |

## Complexity Tracking

| Desviación | Por qué es necesaria | Alternativa más simple descartada porque |
|---|---|---|
| NAT Gateway (coste fijo) | EC2 privada necesita salida a Culqi/Resend/Google/AWS APIs | EC2 pública reduce coste pero contradice el diagrama y amplía superficie de ataque (documentada como opción en research R5) |
| Terraform (nueva herramienta) | FR-015: infraestructura reproducible y revisable | Consola manual no es reproducible ni auditable |

No hay violaciones de principios de la constitución v1.2.0.
