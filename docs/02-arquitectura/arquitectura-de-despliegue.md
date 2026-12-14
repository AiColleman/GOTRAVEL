# 11. Arquitectura de despliegue productivo en AWS (`https://dmgotravell.lat`)

## Propósito

Documentar la topología **real implementada y operativa en producción** de **DMGOTRAVEL** sobre **Amazon Web Services** conforme a [ADR-020](../01-analisis-de-sistema/07-desiciones-arquitectonicas.md), la especificación [`specs/015-aws-deployment`](../../specs/015-aws-deployment/spec.md), el código Terraform en [`infra/terraform/`](../../infra/terraform/) y la evidencia medida en [`validacion-despliegue-aws.md`](../05-validacion-aws/validacion-despliegue-aws.md).

La arquitectura conserva **un único backend de negocio** (Monolito Modular ASP.NET Core 10 con Clean Architecture) y separa la distribución estática del SPA del tráfico dinámico de la API detrás de un único borde global HTTPS: **Amazon Route 53 → Amazon CloudFront + AWS WAF**.

> **Nota sobre regiones AWS en producción:** Los servicios de borde global (**CloudFront**, **AWS WAFv2** con *scope* `CLOUDFRONT` y el certificado **ACM** público de CloudFront) operan en **`us-east-1`**, mientras que la VPC, el cómputo, la base de datos, los buckets S3, ECR, Secrets Manager y CloudWatch operan en **`us-east-2` (Ohio)** en cumplimiento de la *Service Control Policy (SCP)* organizacional de la cuenta AWS (`057122764582`). Toda la infraestructura está parametrizada en Terraform (`var.aws_region`) y es portable sin cambios estructurales.

![Diagrama de despliegue productivo en AWS](../../img/DMGOTRAVEL-despliegue-aws.jpg)

---

# 1. Topología implementada

```mermaid
flowchart TB
    USER["Usuarios (Visitante, Cliente, Admin)<br/>Navegador Web"]
    R53["Amazon Route 53<br/>dmgotravell.lat · Zona Z087465333PTX6OH70X7J"]
    CF["Amazon CloudFront + AWS WAFv2 (us-east-1)<br/>Distribución EBRJKV01W17O0 · ACM TLS 1.3 · HTTP/2+3"]

    USER -->|DNS| R53
    USER -->|HTTPS| CF

    subgraph REGION["Región AWS us-east-2 (Ohio)"]
        subgraph VPC["VPC 10.20.0.0/16 · 2 AZ (us-east-2a / us-east-2b)"]
            subgraph PUB["Subredes públicas (10.20.0.0/24, 10.20.1.0/24)"]
                ALB["Application Load Balancer<br/>HTTPS :443 · ACM origin-api.dmgotravell.lat<br/>Regla X-Origin-Verify"]
                NAT["NAT Gateway + S3 Gateway Endpoint"]
            end
            subgraph PRIV_APP["Subredes privadas App (10.20.10.0/24, 10.20.11.0/24)"]
                EC2["Amazon EC2 (t3.small · AL2023)<br/>Docker · ASP.NET Core 10 :8080<br/>IMDSv2 · Sin SSH (solo SSM)"]
            end
            subgraph PRIV_DATA["Subredes privadas Datos (10.20.20.0/24, 10.20.21.0/24)"]
                RDS[("Amazon RDS PostgreSQL 16.16<br/>db.t4g.micro · KMS + rds.force_ssl=1")]
            end
        end
        S3F[("S3 · Frontend SPA<br/>dmgotravel-prod-frontend-057122764582<br/>React 19 · Vite · Privado (OAC)")]
        S3M[("S3 · Multimedia<br/>dmgotravel-prod-media-057122764582<br/>Privado · Rol IAM media/*")]
        SM["AWS Secrets Manager + KMS<br/>dmgotravel/prod/api"]
        CW["Amazon CloudWatch + SNS<br/>/dmgotravel/prod/api · 8 alarmas"]
        ECR["Amazon ECR<br/>dmgotravel-api (IMMUTABLE)"]
        SSM["AWS Systems Manager<br/>Run Command / Session Manager"]
    end

    EXT["Proveedores Externos<br/>Culqi · Resend (@dmgotravell.lat) · Google OAuth 2.0"]
    GHA["GitHub Actions (AiColleman/GOTRAVEL)<br/>ci.yml + deploy-aws.yml · IAM OIDC"]

    CF -->|"/* y /assets/* (OAC SigV4)"| S3F
    CF -->|"/api/* · /health · /openapi/* · /swagger*"| ALB
    ALB -->|"HTTP :8080 (sg-alb → sg-ec2)"| EC2
    EC2 -->|"TCP 5432 TLS (sg-ec2 → sg-rds)"| RDS
    EC2 -->|"AWS SDK · S3MediaStorage"| S3M
    EC2 -->|"Rol IAM IMDSv2"| SM
    EC2 -->|"awslogs driver"| CW
    EC2 -->|"Salida HTTPS"| NAT
    NAT --> EXT

    GHA -->|"push SHA"| ECR
    GHA -->|"s3 sync + invalidación"| S3F
    GHA -->|"ssm send-command"| SSM
    SSM -->|"/opt/dmgotravel/deploy.sh"| EC2
    EC2 -->|"docker pull"| ECR
```

---

# 2. Dominios, certificados y enrutamiento perimetral

Un único dominio público sirve el SPA y la API bajo esquema ***same-origin***:

| Host | Registro Route 53 (`Z087465333PTX6OH70X7J`) | Destino y función |
|---|---|---|
| `dmgotravell.lat` | `A` / `AAAA` Alias | Distribución CloudFront `EBRJKV01W17O0` (`d3nocuabnjm37o.cloudfront.net`) |
| `www.dmgotravell.lat` | `A` Alias | CloudFront → redirección `301` hacia `https://dmgotravell.lat` vía CloudFront Function `www-redirect` |
| `origin-api.dmgotravell.lat` | `A` Alias | ALB en `us-east-2` (usado por CloudFront para conexión de origen `https-only` con certificado ACM regional) |
| `resend._domainkey`, `rsend`, `send`, `_dmarc` | `TXT` / `CNAME` | Autenticación de correo saliente DKIM, SPF y DMARC para `notificaciones@dmgotravell.lat` en Resend |

### Comportamientos (*Cache Behaviors*) de CloudFront

| Orden | Patrón | Origen | Política de caché | Notas de operación |
|---|---|---|---|---|
| 1 | `/api/*` | `alb-api` (HTTPS `:443`) | `Managed-CachingDisabled` | `Managed-AllViewerExceptHostHeader` (preserva `Cookie`, `Authorization`, `Idempotency-Key`, firmas Culqi y Svix). |
| 2 | `/health` | `alb-api` (HTTPS `:443`) | `Managed-CachingDisabled` | Sondeo público de salud de PostgreSQL, caché y mensajería. |
| 3 | `/openapi/*` | `alb-api` (HTTPS `:443`) | `Managed-CachingDisabled` | Especificación OpenAPI. |
| 4 | `/swagger*` | `alb-api` (HTTPS `:443`) | `Managed-CachingDisabled` | UI de documentación cuando está habilitada. |
| 5 | `/assets/*` | `s3-frontend` (OAC) | `Managed-CachingOptimized` | Artefactos Vite con hash → `Cache-Control: public, max-age=31536000, immutable`. |
| Default | `/*` | `s3-frontend` (OAC) | `Managed-CachingOptimized` | CloudFront Function `www-redirect` (*viewer-request*) redirige `www.` a apex y reescribe rutas SPA profundas a `/index.html` sin alterar errores `404`/`403` `ProblemDetails` de la API. |

Ventajas directas del modelo *same-origin* en producción:
- `VITE_API_BASE_URL=""` en `frontend-peru-premium/.env.production` (consumo relativo `/api/v1/...`).
- `Cors__AllowedOrigins__0=https://dmgotravell.lat`.
- `AuthCookies__SameSite=Lax` + `Secure` + `HttpOnly`.

---

# 3. Red privada (VPC) y Security Groups encadenados

| Elemento | Valor desplegado (`infra/terraform/modules/network`) |
|---|---|
| **VPC CIDR** | `10.20.0.0/16` (`dns_support = true`, `dns_hostnames = true`) |
| **Zonas de disponibilidad** | `us-east-2a` (AZ A) y `us-east-2b` (AZ B) |
| **Subredes públicas** | `10.20.0.0/24` (A), `10.20.1.0/24` (B) → ALB + NAT Gateway |
| **Subredes privadas de aplicación** | `10.20.10.0/24` (A), `10.20.11.0/24` (B) → Instancia EC2 |
| **Subredes privadas de datos** | `10.20.20.0/24` (A), `10.20.21.0/24` (B) → RDS DB Subnet Group (sin ruta a Internet) |
| **Salida controlada y Endpoints** | 1 NAT Gateway en AZ A + **Gateway VPC Endpoint para S3** (tráfico a `media/*` y capas ECR sin costo NAT) |

### Cadena de Security Groups

| Security Group | Reglas de entrada (*Ingress*) | Reglas de salida (*Egress*) |
|---|---|---|
| `dmgotravel-prod-sg-alb` | `443/TCP` **exclusivamente** desde el *managed prefix list* oficial de CloudFront (`com.amazonaws.global.cloudfront.origin-facing`, `pl-b6a144df`). Cero exposición a `0.0.0.0/0`. | `8080/TCP` → `sg-ec2` |
| `dmgotravel-prod-sg-ec2` | `8080/TCP` **exclusivamente** desde `sg-alb`. **Sin puerto 22.** | `443/TCP` → `0.0.0.0/0` (vía NAT / S3 Endpoint); `5432/TCP` → `sg-rds` |
| `dmgotravel-prod-sg-rds` | `5432/TCP` **exclusivamente** desde `sg-ec2` | Sin reglas de salida hacia Internet |

Defensa adicional en capa 7: CloudFront inyecta la cabecera secreta `X-Origin-Verify` (40 caracteres aleatorios generados en Terraform) y el *listener* `:443` del ALB devuelve `403 Forbidden` por defecto a cualquier solicitud que no la presente.

---

# 4. Especificación de recursos desplegados

## 4.1 Amazon CloudFront + AWS WAF (`infra/terraform/modules/edge`)
- Distribución `EBRJKV01W17O0` con `PriceClass_All` (incluye PoPs en Sudamérica), `TLSv1.2_2021`, HTTP/2 y HTTP/3, certificado ACM en `us-east-1` para `dmgotravell.lat` y `www.dmgotravell.lat`.
- Política de cabeceras `dmgotravel-prod-security-headers`: HSTS (`31536000 s`, `includeSubDomains`, `preload`), `X-Content-Type-Options: nosniff`, `Referrer-Policy: strict-origin-when-cross-origin` y `X-Frame-Options: DENY`.
- Web ACL `dmgotravel-prod-edge` (*scope* `CLOUDFRONT`, `us-east-1`) con 5 reglas: `AWSManagedRulesAmazonIpReputationList`, `AWSManagedRulesKnownBadInputsRuleSet`, `AWSManagedRulesCommonRuleSet` (con override de `SizeRestrictions_BODY` para subidas multimedia `≤ 5 MB`), *rate limit* `100 req / 5 min / IP` en `/api/v1/auth/` y *rate limit* global `1,000 req / 5 min / IP`.

## 4.2 Buckets Amazon S3 (`infra/terraform/modules/storage`)
- **Frontend (`dmgotravel-prod-frontend-057122764582`):** *Block Public Access* total, `BucketOwnerEnforced`, versionado, cifrado SSE-S3 y política exclusiva para `cloudfront.amazonaws.com` (`AWS:SourceArn` de `EBRJKV01W17O0`) + denegación explícita de transporte no TLS (`403` ante acceso directo).
- **Multimedia (`dmgotravel-prod-media-057122764582`):** *Block Public Access* total, versionado, cifrado SSE-S3 y denegación no TLS. Consumido únicamente por el rol IAM de EC2 sobre `media/*` mediante `S3MediaStorage`.
- **Estado Terraform (`dmgotravel-tfstate-057122764582`):** Creado en `infra/terraform/bootstrap` con versionado, cifrado, bloqueo nativo S3 (`use_lockfile = true`) y protección `prevent_destroy`.

## 4.3 Application Load Balancer y Amazon EC2 (`infra/terraform/modules/compute`)
- **ALB (`dmgotravel-prod-alb`):** Subredes públicas A/B, `drop_invalid_header_fields = true`, listener `:443` (`ELBSecurityPolicy-TLS13-1-2-2021-06`) hacia target group `dmgotravel-prod-api-tg` (`HTTP :8080`, health check `GET /health` cada 15 s).
- **EC2 (`i-048d5a1d31d55de99`):** Amazon Linux 2023 (`x86_64`), tipo `t3.small` (2 vCPU, 2 GiB RAM), subred privada App A, volumen raíz `gp3` 20 GiB cifrado con KMS, **IMDSv2 obligatorio** (`http_tokens = required`, `hop_limit = 2`), sin par SSH y etiqueta `Role = dmgotravel-api` para selección por SSM.

## 4.4 Amazon RDS for PostgreSQL (`infra/terraform/modules/data`)
- Instancia `dmgotravel-prod-db` (`db.t4g.micro`), motor **PostgreSQL `16.16`**, almacenamiento `gp3` 20 GiB (autoescalado hasta 100 GiB) cifrado con clave KMS dedicada (`alias/dmgotravel-prod-data`).
- `PubliclyAccessible = false`, grupo de parámetros `postgres16` con `rds.force_ssl = 1` y `log_min_duration_statement = 500`, contraseña maestra gestionada por RDS en Secrets Manager, rol de aplicación `dmgotravel_app` de privilegio acotado, `deletion_protection = true` y backups automáticos.

## 4.5 AWS Secrets Manager, CloudWatch y Entrega Continua OIDC
- **Secrets Manager (`dmgotravel/prod/api`):** Almacena cifrados con KMS `ConnectionStrings__DefaultConnection`, `Jwt__PrivateKeyPem` (RSA-2048), `Culqi__*`, `Resend__ApiKey` / `Resend__WebhookSecret` y `GoogleOAuth__*`.
- **CloudWatch (`/dmgotravel/prod/api`):** Retención de 30 días + tópico SNS `dmgotravel-prod-alarms` con 8 alarmas (ALB `5xx`, `UnHealthyHostCount`, latencia `p95 > 1s`, CPU/Status EC2 y CPU/Espacio/Conexiones RDS).
- **CI/CD (`AiColleman/GOTRAVEL`):** `.github/workflows/ci.yml` valida `.NET 10`, PostgreSQL, Redis, RabbitMQ, Vitest/Vite y `terraform fmt/validate`. Al aprobar en `main`, `.github/workflows/deploy-aws.yml` asume por **OIDC** el rol `dmgotravel-prod-gha-deploy` (cero llaves AWS en GitHub), publica `dmgotravel-api:<git-sha>` en **Amazon ECR** (`IMMUTABLE`), sincroniza el SPA en S3 invalidando CloudFront y ejecuta `/opt/dmgotravel/deploy.sh <sha>` vía **SSM Run Command** con verificación `/health` (120 s) y *rollback* automático al SHA previo ante cualquier fallo.

---

# 5. Rendimiento y validación medida en producción

Resultados verificados contra la infraestructura desplegada (detalle completo en [`validacion-despliegue-aws.md`](../05-validacion-aws/validacion-despliegue-aws.md)):

| Prueba ejecutada | Resultado medido |
|---|---|
| **Línea base `k6` (`50 VUs`, 20 s)** | `7,101` peticiones (`352.94 req/s`), **`p95 = 144.51 ms`**, **`0.00%` errores** |
| **Estrés `k6` (`2,000 VUs` pico, 70 s)** | `105,663` peticiones (`1,497.20 req/s`), **`p95 = 219.54 ms`**, **`99.91%` HTTP 200** (`0.08%` `5xx`), `389 MB` servidos |
| **Rollback operativo por SHA (SSM)** | Reversión completa de contenedor verificando `/health = 200` en **8 segundos** |
| **Persistencia S3 + Aislamiento** | Objetos en `media/*` intactos tras reemplazos de contenedor; acceso directo a S3 (`403`) y ALB/RDS bloqueado |

---

# 6. Ruta de evolución prevista (sin rediseñar capas de negocio)

| Necesidad futura | Cambio declarativo soportado por el código actual |
|---|---|
| Escalado horizontal multi-instancia | Auto Scaling Group (2+ instancias EC2 en AZ A/B) detrás del mismo ALB |
| Caché y rate-limiting multi-nodo | Amazon ElastiCache for Redis 7 → `Caching__Provider=Redis` (`ADR-019`) |
| Mensajería distribuida multi-consumidor | Amazon MQ for RabbitMQ 4 → `Messaging__Provider=RabbitMq` (`ADR-018`) |
| Alta disponibilidad de base de datos | Activar `multi_az = true` en `module.data` (Amazon RDS Multi-AZ) |
| Endurecimiento WAF tras observación | Cambiar `waf_count_mode = false` en `production.tfvars` para modo `Block` |
