# 11. Arquitectura de despliegue (AWS · sa-east-1)

## Propósito

Definir cómo se despliegan los componentes de **DMGOTRAVEL** en producción sobre **Amazon Web Services**, región **`sa-east-1` (São Paulo)**, según la decisión [ADR-020](../01-analisis-de-sistema/07-desiciones-arquitectonicas.md) y la especificación [`specs/015-aws-deployment`](../../specs/015-aws-deployment/spec.md).

La arquitectura mantiene **un único backend de negocio** (Monolito Modular ASP.NET Core 10 con Clean Architecture) y separa el flujo de archivos estáticos del frontend del flujo de la API, ambos detrás de un único punto de entrada: **CloudFront + AWS WAF**.

> Historial: la topología anterior (Cloudflare DNS → Vercel / Cloudflare Proxy → Render → Supabase + R2) queda reemplazada por ADR-020. Ver ADR-004, ADR-006, ADR-012, ADR-013 y ADR-014 (*Superseded*).

![Diagrama de despliegue AWS](../../img/DMGOTRAVEL-despliegue-aws.jpg)

---

# 1. Topología

```mermaid
flowchart TB
    USER["Usuarios<br/>Navegador web"]
    R53["Amazon Route 53<br/>DNS del dominio"]
    CF["Amazon CloudFront + AWS WAF<br/>CDN · HTTPS · reglas de seguridad"]

    USER -->|DNS| R53
    USER -->|HTTPS| CF

    subgraph REGION["Región AWS sa-east-1"]
        subgraph VPC["VPC 10.20.0.0/16 · 2 AZ (A / B)"]
            subgraph PUB["Subredes públicas"]
                ALB["Application Load Balancer<br/>HTTPS · health checks"]
                NAT["NAT Gateway"]
            end
            subgraph PRIV_APP["Subredes privadas de aplicación"]
                EC2["Amazon EC2<br/>Docker · ASP.NET Core 10<br/>Monolito modular · :8080"]
            end
            subgraph PRIV_DATA["Subredes privadas de datos"]
                RDS[("Amazon RDS<br/>PostgreSQL 16 · cifrado KMS")]
            end
        end
        S3F[("S3 · Frontend<br/>React 19 · Vite · privado (OAC)")]
        S3M[("S3 · Multimedia<br/>privado · acceso IAM")]
        SM["Secrets Manager"]
        CW["CloudWatch<br/>Logs · métricas · alarmas"]
        ECR["Amazon ECR<br/>imágenes por commit SHA"]
        SSM["AWS Systems Manager<br/>Run Command / Session Manager"]
    end

    GHA["GitHub Actions<br/>CI · OIDC"]

    CF -->|"default /*"| S3F
    CF -->|"/api/* · /health · /openapi/* · /swagger*"| ALB
    ALB -->|"HTTP :8080 (SG)"| EC2
    EC2 -->|"TCP 5432 TLS"| RDS
    EC2 -->|"AWS SDK · S3MediaStorage"| S3M
    EC2 -->|"IAM role"| SM
    EC2 -->|"logs / métricas"| CW
    EC2 -->|"salida a Culqi / Resend / Google"| NAT

    GHA -->|"push imagen"| ECR
    GHA -->|"s3 sync + invalidación"| S3F
    GHA -->|"send-command"| SSM
    SSM -->|"actualizar contenedor"| EC2
    EC2 -->|"docker pull"| ECR
```

---

# 2. Dominios y enrutamiento

Un único dominio público sirve frontend y API (*same-origin*):

| Host | Registro Route 53 | Destino |
|---|---|---|
| `dmgotravel.com` | A/AAAA Alias | Distribución CloudFront |
| `www.dmgotravel.com` | A/AAAA Alias | Distribución CloudFront (redirección a apex mediante CloudFront Function) |
| `origin-api.dmgotravel.com` | A Alias | ALB (solo para que CloudFront valide el certificado TLS del origen; el ALB rechaza tráfico que no venga de CloudFront) |

Comportamientos (*behaviors*) de CloudFront:

| Patrón | Origen | Caché | Notas |
|---|---|---|---|
| `/api/*` | ALB (HTTPS) | `CachingDisabled` | Origin request policy `AllViewerExceptHostHeader` (reenvía cookies, query strings, `Authorization`, `Idempotency-Key`, firmas de webhooks). Métodos: todos. |
| `/health` | ALB | `CachingDisabled` | Usado por monitoreo externo y frontend. |
| `/openapi/*`, `/swagger*` | ALB | `CachingDisabled` | Puede restringirse por WAF en producción. |
| `/assets/*` | S3 frontend (OAC) | `CachingOptimized` | Archivos con hash de Vite → `Cache-Control: public, max-age=31536000, immutable`. |
| `/*` (default) | S3 frontend (OAC) | `CachingOptimized` | CloudFront Function *viewer-request* reescribe rutas del SPA sin extensión a `/index.html`. |

> [!IMPORTANT]
> El *fallback* del SPA se hace con una **CloudFront Function asociada solo al comportamiento por defecto**, no con *custom error responses* 403/404 a nivel de distribución, porque estas también reescribirían los `404`/`403` `ProblemDetails` de la API.

Consecuencias del modelo *same-origin*:

- `VITE_API_BASE_URL` queda vacío en el build de producción (el SPA llama a `/api/v1/...` relativo).
- `Cors__AllowedOrigins__0=https://dmgotravel.com` (CORS prácticamente no interviene).
- `AuthCookies__SameSite=Lax` (ya no se requiere `SameSite=None` cross-site como con Vercel → Render).

---

# 3. Red (VPC)

| Elemento | Valor |
|---|---|
| CIDR VPC | `10.20.0.0/16` |
| AZ | `sa-east-1a` (A), `sa-east-1b` (B) |
| Subredes públicas | `10.20.0.0/24` (A), `10.20.1.0/24` (B) → ALB, NAT Gateway |
| Subredes privadas de aplicación | `10.20.10.0/24` (A), `10.20.11.0/24` (B) → EC2 |
| Subredes privadas de datos | `10.20.20.0/24` (A), `10.20.21.0/24` (B) → RDS (DB subnet group) |
| Salida a Internet | 1 NAT Gateway en AZ A (Culqi, Resend, Google, ECR, SSM, Secrets Manager) |
| VPC endpoints | Gateway endpoint S3 (gratuito; tráfico a buckets de multimedia y capas ECR sin NAT) |

## Security Groups (por origen)

| SG | Entrada | Salida |
|---|---|---|
| `sg-alb` | 443/TCP solo desde la *managed prefix list* `com.amazonaws.global.cloudfront.origin-facing` | 8080/TCP → `sg-ec2` |
| `sg-ec2` | 8080/TCP solo desde `sg-alb`. **Sin puerto 22.** | 443/TCP → 0.0.0.0/0 (vía NAT); 5432/TCP → `sg-rds` |
| `sg-rds` | 5432/TCP solo desde `sg-ec2` | — |

Además, CloudFront añade la cabecera secreta `X-Origin-Verify` y el *listener* HTTPS del ALB responde `403` a cualquier petición que no la incluya (defensa adicional contra acceso directo al ALB).

---

# 4. Componentes

## 4.1 Amazon Route 53

Zona hospedada pública del dominio. Registros Alias a CloudFront y al ALB, y registros de validación DNS de ACM.

## 4.2 Amazon CloudFront + AWS WAF

- Certificado ACM **en `us-east-1`** (requisito de CloudFront) para `dmgotravel.com` y `www.dmgotravel.com`.
- Web ACL de WAF con *scope* `CLOUDFRONT` (también en `us-east-1`) con:
  - `AWSManagedRulesCommonRuleSet` (excluyendo `SizeRestrictions_BODY` para las rutas de subida de imágenes ≤ 5 MB);
  - `AWSManagedRulesKnownBadInputsRuleSet`;
  - `AWSManagedRulesAmazonIpReputationList`;
  - regla *rate-based* por IP (p. ej. 1 000 solicitudes / 5 min) y una más estricta para `/api/v1/auth/*`.
- TLS mínimo `TLSv1.2_2021`, HTTP → HTTPS, HTTP/2 y HTTP/3.
- *Response headers policy* con HSTS, `X-Content-Type-Options`, `Referrer-Policy` y CSP para el frontend.

## 4.3 S3 · Frontend

- Bucket privado con *Block Public Access* completo y política que solo permite `s3:GetObject` al principal `cloudfront.amazonaws.com` condicionado al ARN de la distribución (**OAC**).
- Contenido: salida de `npm run build` de `frontend-peru-premium/` (React 19 · TypeScript · Vite).
- Versionado activado para poder restaurar un despliegue anterior.

## 4.4 Application Load Balancer

- En las dos subredes públicas; *listener* 443 con certificado ACM regional (`sa-east-1`) para `origin-api.dmgotravel.com`; *listener* 80 → redirección 301 a 443.
- *Target group* HTTP:8080 (tipo `instance`) con *health check* `GET /health`, código esperado `200`, intervalo 15 s, umbral sano 2, no sano 3.
- *Deregistration delay* 30 s para despliegues sin cortes abruptos.
- Logs de acceso en un bucket S3 de logs (opcional en v1).

## 4.5 Amazon EC2

| Atributo | Valor v1 |
|---|---|
| AMI | Amazon Linux 2023 (x86_64) |
| Tipo | `t3.small` (2 vCPU, 2 GiB) — revisar con métricas reales |
| Subred | Privada de aplicación AZ A |
| Disco | EBS gp3 20 GiB cifrado (KMS) |
| Metadatos | IMDSv2 obligatorio (`HttpTokens=required`, *hop limit* 2 para contenedores) |
| Acceso | AWS Systems Manager (Session Manager / Run Command). Sin par de claves SSH ni puerto 22. |
| Software | Docker, AWS CLI v2, agente SSM (preinstalado), script `/opt/dmgotravel/deploy.sh` |
| Contenedor | Imagen ECR `dmgotravel-api:<commit-sha>`, `--restart unless-stopped`, `-p 8080:8080`, log driver `awslogs` |

El contenedor es **stateless**: Data Protection keys en PostgreSQL, multimedia en S3, sin dependencias del disco local.

## 4.6 Amazon RDS for PostgreSQL

| Atributo | Valor v1 |
|---|---|
| Motor | PostgreSQL 16 |
| Clase | `db.t4g.micro` (escalable a `db.t4g.small`) |
| Despliegue | Single-AZ en v1 (DB subnet group en 2 AZ; Multi-AZ como evolución) |
| Almacenamiento | gp3 20 GiB, autoescalado hasta 100 GiB, cifrado con KMS |
| Red | Subredes privadas de datos, `PubliclyAccessible=false` |
| TLS | Parámetro `rds.force_ssl=1`; cadena de conexión con `SSL Mode=Require` |
| Backups | Automáticos 7 días + snapshot final; *deletion protection* activada |
| Credenciales | Usuario maestro gestionado por RDS en Secrets Manager; usuario de aplicación `dmgotravel_app` con privilegios sobre su base de datos |

## 4.7 S3 · Multimedia

- Bucket privado (`dmgotravel-media-<cuenta>-sa-east-1`) con *Block Public Access*, cifrado SSE-S3 (o SSE-KMS), versionado.
- Acceso **solo** desde el rol de instancia EC2 (`s3:GetObject`, `s3:PutObject`, `s3:DeleteObject` sobre el prefijo `media/`).
- El backend sigue sirviendo las imágenes públicas por `GET /api/v1/media/{assetId}` (control de publicación `IsAssetPubliclyReadableAsync` intacto); CloudFront puede cachear esa ruta en una fase posterior.
- Adaptador nuevo `S3MediaStorage` (implementa `IMediaStorage`) en `DMGoTravel.Infrastructure`.

## 4.8 AWS Secrets Manager

Secreto JSON `dmgotravel/prod/api` con los valores sensibles (ver §6). El script de despliegue lo lee con el rol de la instancia y genera un archivo de entorno temporal (`chmod 600`) que se pasa a `docker run --env-file` y se elimina tras el arranque.

## 4.9 Amazon CloudWatch

- Grupo de logs `/dmgotravel/prod/api` (retención 30 días) mediante el *log driver* `awslogs`.
- Alarmas (notificación SNS por correo): ALB `HTTPCode_Target_5XX_Count`, `UnHealthyHostCount ≥ 1`, `TargetResponseTime p95`, EC2 `CPUUtilization` y `StatusCheckFailed`, RDS `CPUUtilization`, `FreeStorageSpace`, `DatabaseConnections`, WAF `BlockedRequests` (informativa).

## 4.10 Amazon ECR, GitHub Actions y Systems Manager

```text
push a main
   |
   v
GitHub Actions  (ci.yml: build + tests .NET y frontend)
   |
   v
deploy-aws.yml  (OIDC -> rol IAM gha-deploy)
   |-- docker build -> push ECR dmgotravel-api:<sha>
   |-- npm run build -> aws s3 sync -> CloudFront invalidation (/index.html)
   '-- aws ssm send-command (AWS-RunShellScript) -> /opt/dmgotravel/deploy.sh <sha>
                                                       |
                                                       |-- docker pull <sha>
                                                       |-- leer secreto -> env-file
                                                       |-- reemplazar contenedor
                                                       '-- verificar GET /health = 200 (si falla: volver al SHA anterior)
```

- ECR con *tag immutability* y *scan on push*; política de ciclo de vida que conserva las últimas 20 imágenes.
- Rollback: re-ejecutar el workflow (`workflow_dispatch`) con el SHA anterior.

---

# 5. Flujos

## 5.1 Petición de API

```mermaid
sequenceDiagram
    actor U as Usuario
    participant CF as CloudFront + WAF
    participant ALB as ALB
    participant API as EC2 · DMGOTRAVEL API
    participant DB as RDS PostgreSQL

    U->>CF: HTTPS GET /api/v1/catalog
    CF->>CF: Reglas WAF / rate limit
    CF->>ALB: HTTPS + X-Origin-Verify
    ALB->>API: HTTP :8080 (X-Forwarded-For / Proto)
    API->>DB: Consulta (TLS)
    DB-->>API: Resultado
    API-->>U: 200 JSON
```

## 5.2 Pago con Culqi

Sin cambios funcionales respecto a `002-pagos`. El webhook se registra en Culqi como `https://dmgotravel.com/api/v1/webhooks/culqi` y entra por CloudFront + WAF → ALB → API (validación HMAC-SHA256 e idempotencia intactas). Igual para Resend: `https://dmgotravel.com/api/v1/webhooks/resend`.

## 5.3 Trabajos en segundo plano

`ReservationExpiryWorker`, `NotificationDispatchWorker`, `PendingAuditRecoveryWorker`, `IdempotencyCleanupService` y `ExportCleanupService` se ejecutan dentro del mismo contenedor en modo `Messaging:Provider=InProcess` sobre las tablas *outbox* de PostgreSQL. Con una sola instancia EC2 no hay ejecución duplicada; los workers ya son idempotentes para una evolución multi-instancia.

---

# 6. Configuración y secretos

| Variable | Origen | Valor producción |
|---|---|---|
| `ASPNETCORE_ENVIRONMENT` | script de despliegue | `Production` |
| `ConnectionStrings__DefaultConnection` | Secrets Manager | `Host=<rds-endpoint>;Port=5432;Database=dmgotravel;Username=dmgotravel_app;Password=...;SSL Mode=Require` |
| `Database__AutoMigrateOnStartup` | script | `true` (instancia única; ver research R8) |
| `Jwt__PrivateKeyPem` | Secrets Manager | PEM PKCS#8 |
| `Jwt__Issuer` / `Jwt__Audience` | script | `DMGoTravel.Api` / `DMGoTravel.Client` |
| `Culqi__PublicKey` / `Culqi__SecretKey` / `Culqi__WebhookSecret` | Secrets Manager | — |
| `Resend__ApiKey` / `Resend__WebhookSecret` | Secrets Manager | — |
| `Resend__FromEmail` / `Resend__FrontendBaseUrl` | script | `notificaciones@dmgotravel.com` / `https://dmgotravel.com` |
| `GoogleOAuth__ClientId` / `GoogleOAuth__ClientSecret` | Secrets Manager | — |
| `GoogleOAuth__RedirectUri` / `GoogleOAuth__FrontendBaseUrl` | script | `https://dmgotravel.com/acceso` / `https://dmgotravel.com` |
| `Cors__AllowedOrigins__0` | script | `https://dmgotravel.com` |
| `AuthCookies__SameSite` | script | `Lax` |
| `Media__Provider` | script | `S3` |
| `S3Media__BucketName` / `S3Media__Region` / `S3Media__KeyPrefix` | script | `<bucket>` / `sa-east-1` / `media/` |
| `Caching__Provider` | script | `Memory` |
| `Messaging__Provider` | script | `InProcess` |
| `AdminBootstrap__*` | Secrets Manager (solo primer arranque) | — |

Las credenciales de AWS **no** se configuran como variables: el SDK usa la cadena por defecto (rol de instancia vía IMDSv2). El contrato completo está en [`runtime-config-contract.md`](../../specs/015-aws-deployment/contracts/runtime-config-contract.md).

---

# 7. Seguridad (resumen)

- S3 privado + OAC; RDS en subredes privadas sin acceso público.
- Security Groups encadenados por origen (CloudFront → ALB → EC2 → RDS).
- IAM de mínimo privilegio: rol de instancia EC2 y rol OIDC de GitHub con permisos acotados a recursos concretos.
- TLS extremo a extremo hasta el ALB; TLS hacia RDS; IMDSv2; EBS/RDS/S3 cifrados.
- Sin SSH público; acceso operativo solo por SSM Session Manager (auditado en CloudTrail).
- Secretos solo en Secrets Manager; ninguno en Git, imagen Docker o GitHub.

---

# 8. API Gateway

No se implementa un API Gateway independiente (ADR-017 sigue vigente). CloudFront + ALB cubren TLS, WAF, rate limiting perimetral y enrutamiento por ruta.

---

# 9. Evolución

| Necesidad | Evolución prevista |
|---|---|
| Alta disponibilidad de cómputo | Auto Scaling Group (mín. 2, AZ A/B) detrás del mismo ALB |
| Caché distribuida multi-instancia | Amazon ElastiCache for Redis → `Caching__Provider=Redis` (ADR-019) |
| Mensajería desacoplada | Amazon MQ for RabbitMQ → `Messaging__Provider=RabbitMq` (ADR-018) |
| Alta disponibilidad de datos | RDS Multi-AZ |
| Cache de multimedia | Behavior CloudFront para `/api/v1/media/*` con caché |
| Reducir coste de NAT | VPC Interface Endpoints (ECR, SSM, Secrets Manager, Logs) o NAT por instancia |

Estas opciones no forman parte de la primera versión en AWS.
