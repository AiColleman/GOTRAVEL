# Data Model (Infraestructura): Despliegue AWS

**Feature**: `015-aws-deployment` | **Date**: 2026-12-10

Esta feature no cambia el modelo de dominio ni el esquema PostgreSQL (`001`–`014`). Este documento modela los **recursos de infraestructura**, sus atributos clave, relaciones y reglas de validación. Convención de nombres: `dmgotravel-<env>-<recurso>`; etiquetas obligatorias `Project=dmgotravel`, `Environment=<env>`, `ManagedBy=terraform`.

## Diagrama de relaciones

```mermaid
erDiagram
    ROUTE53_ZONE ||--o{ DNS_RECORD : contiene
    DNS_RECORD }o--|| CLOUDFRONT_DISTRIBUTION : "alias apex/www"
    DNS_RECORD }o--|| ALB : "alias origin-api"
    CLOUDFRONT_DISTRIBUTION ||--|| WAF_WEB_ACL : protegida_por
    CLOUDFRONT_DISTRIBUTION ||--|| ACM_CERT_US_EAST_1 : usa
    CLOUDFRONT_DISTRIBUTION ||--|| S3_FRONTEND : "origen OAC"
    CLOUDFRONT_DISTRIBUTION ||--|| ALB : "origen HTTPS"
    ALB ||--|| ACM_CERT_SA_EAST_1 : usa
    ALB ||--|| TARGET_GROUP : reenvia
    TARGET_GROUP ||--|{ EC2_INSTANCE : registra
    EC2_INSTANCE ||--|| INSTANCE_ROLE : asume
    INSTANCE_ROLE ||--o{ S3_MEDIA : "RW media/*"
    INSTANCE_ROLE ||--|| APP_SECRET : lee
    INSTANCE_ROLE ||--|| ECR_REPOSITORY : pull
    INSTANCE_ROLE ||--|| LOG_GROUP : escribe
    EC2_INSTANCE ||--|| RDS_INSTANCE : "5432 TLS"
    RDS_INSTANCE ||--|| KMS_KEY : cifrada_con
    GHA_DEPLOY_ROLE ||--|| ECR_REPOSITORY : push
    GHA_DEPLOY_ROLE ||--|| S3_FRONTEND : sync
    GHA_DEPLOY_ROLE ||--|| CLOUDFRONT_DISTRIBUTION : invalida
    GHA_DEPLOY_ROLE ||--|| EC2_INSTANCE : "ssm send-command"
```

## Recursos

### Network

| Recurso | Atributos clave | Reglas |
|---|---|---|
| VPC | `cidr=10.20.0.0/16`, DNS hostnames/support = true | — |
| Subnet (×6) | public A/B `10.20.0.0/24`,`10.20.1.0/24`; app A/B `10.20.10.0/24`,`10.20.11.0/24`; data A/B `10.20.20.0/24`,`10.20.21.0/24` | `map_public_ip_on_launch` solo en públicas |
| Internet Gateway | 1 | Ruta `0.0.0.0/0` solo en tabla pública |
| NAT Gateway | 1 en public A + EIP | Ruta `0.0.0.0/0` de tablas app → NAT; tablas data sin salida a Internet |
| VPC Endpoint S3 (Gateway) | asociado a tablas app | — |
| SG `alb` | in 443 desde prefix list CloudFront; out 8080 → `sg-ec2` | Nunca `0.0.0.0/0` en entrada |
| SG `ec2` | in 8080 desde `sg-alb`; out 443 `0.0.0.0/0`, 5432 → `sg-rds` | Sin 22 |
| SG `rds` | in 5432 desde `sg-ec2` | Sin salida necesaria |

### Edge

| Recurso | Atributos clave | Reglas |
|---|---|---|
| Route 53 Hosted Zone | `dmgotravel.com` | NS delegados en el registrador |
| ACM Certificate (us-east-1) | `dmgotravel.com`, `www.dmgotravel.com`, validación DNS | Debe estar `ISSUED` antes de CloudFront |
| ACM Certificate (sa-east-1) | `origin-api.dmgotravel.com` | Para el *listener* HTTPS del ALB |
| CloudFront Distribution | aliases apex/www, `PriceClass_All` (incluye Sudamérica), `TLSv1.2_2021`, HTTP/2+3, `default_root_object=index.html`, logging opcional | Ver [edge-routing-contract.md](contracts/edge-routing-contract.md) |
| Origin Access Control | tipo `s3`, firma `always`, `sigv4` | — |
| CloudFront Function | `spa-rewrite` (viewer-request, default behavior), `www-redirect` | Runtime `cloudfront-js-2.0` |
| WAF Web ACL | `scope=CLOUDFRONT`, región us-east-1 | Reglas en R15 de research |

### Compute

| Recurso | Atributos clave | Reglas |
|---|---|---|
| ALB | internet-facing, subredes públicas A/B, `drop_invalid_header_fields=true`, `idle_timeout=60` | Deletion protection en prod |
| Listener 443 | cert sa-east-1, policy `ELBSecurityPolicy-TLS13-1-2-2021-06`; default action `fixed-response 403`; regla 1: header `X-Origin-Verify` = secreto → forward TG | — |
| Listener 80 | redirect 301 → 443 | — |
| Target Group | HTTP 8080, `target_type=instance`, health `/health` 200, interval 15 s, healthy 2, unhealthy 3, deregistration 30 s | — |
| EC2 Instance | AL2023 x86_64, `t3.small`, subnet app A, EBS gp3 20 GiB cifrado, `metadata_options{http_tokens=required, http_put_response_hop_limit=2}`, sin `key_name`, `user_data=deploy/ec2/user-data.sh`, tag `Role=dmgotravel-api` | El tag es el selector de SSM |
| Instance Role | Ver políticas en [cicd-deploy-contract.md](contracts/cicd-deploy-contract.md) | Mínimo privilegio |

### Data

| Recurso | Atributos clave | Reglas |
|---|---|---|
| KMS Key | `alias/dmgotravel-prod-data`, rotación anual | Usada por RDS, EBS, Secrets |
| DB Subnet Group | subredes data A/B | — |
| DB Parameter Group | familia `postgres16`, `rds.force_ssl=1`, `log_min_duration_statement=500` | — |
| RDS Instance | `postgres 16.x`, `db.t4g.micro`, gp3 20→100 GiB, `storage_encrypted`, `publicly_accessible=false`, `backup_retention_period=7`, `deletion_protection=true`, `skip_final_snapshot=false`, `manage_master_user_password=true`, `performance_insights_enabled=true`, `auto_minor_version_upgrade=true`, ventana mantenimiento dom 08:00–09:00 UTC | — |

### Storage

| Recurso | Atributos clave | Reglas |
|---|---|---|
| S3 Frontend | `dmgotravel-prod-frontend-<account>`; BPA total; versionado; SSE-S3; policy solo `cloudfront.amazonaws.com` con `AWS:SourceArn` = distribución | Lifecycle: versiones antiguas 30 días |
| S3 Media | `dmgotravel-prod-media-<account>`; BPA total; versionado; SSE-S3/KMS; `ObjectOwnership=BucketOwnerEnforced` | Policy deniega `aws:SecureTransport=false` |
| S3 Logs (opcional) | logs de ALB/CloudFront; lifecycle 90 días | — |
| ECR Repository | `dmgotravel-api`, `image_tag_mutability=IMMUTABLE`, `scan_on_push=true`, lifecycle conservar 20 | — |

### Secrets & Observability

| Recurso | Atributos clave | Reglas |
|---|---|---|
| Secret `dmgotravel/prod/api` | JSON de claves en [runtime-config-contract.md](contracts/runtime-config-contract.md); KMS propio | Terraform crea el secreto **sin valor**; el valor se carga manualmente / CLI |
| Secret `X-Origin-Verify` | valor aleatorio (`random_password`) compartido por CloudFront y ALB | Rotable |
| CloudWatch Log Group | `/dmgotravel/prod/api`, retención 30 días | — |
| SNS Topic | `dmgotravel-prod-alarms`, suscripción email | Confirmar suscripción |
| Alarmas | ALB 5xx ≥ 5/5 min; UnHealthyHostCount ≥ 1 (2/2 min); TargetResponseTime p95 > 1 s (3/5 min); EC2 CPU > 80% 10 min; StatusCheckFailed ≥ 1; RDS CPU > 80% 10 min; FreeStorageSpace < 2 GiB; DatabaseConnections > 80 | — |
| Budget | presupuesto mensual con alerta 80%/100% | Creado en bootstrap |

## Configuración de aplicación nueva (`appsettings.json`)

```json
{
  "Media": { "Provider": "Local" },
  "S3Media": { "BucketName": "", "Region": "sa-east-1", "KeyPrefix": "media/" }
}
```

Validación al arrancar: si `Media:Provider = S3` y `S3Media:BucketName` está vacío → la API no arranca (fallo explícito, igual que los guardas de webhooks).

## Mapeo `IMediaStorage` → S3

| Operación | Llamada S3 | Comportamiento |
|---|---|---|
| `SaveAsync(key, bytes, contentType)` | `PutObject` en `{KeyPrefix}{key}` con `ContentType` | Clave validada (sin `..`, sin `/` inicial) como en `LocalSandboxMediaStorage` |
| `ReadAsync(key)` | `GetObject` | `NoSuchKey`/`404` → `null`; devuelve `ContentType` del objeto |
| `DeleteAsync(key)` | `DeleteObject` | Idempotente (no falla si no existe) |
