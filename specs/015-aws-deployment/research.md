# Research: Despliegue productivo en AWS (us-east-2 + Edge us-east-1)

**Feature**: `015-aws-deployment` | **Date**: 2026-12-10

Cada decisión sigue el formato *Decision / Rationale / Alternatives considered*.

---

## R1. Región

- **Decision**: `us-east-2` (Ohio) para todos los recursos regionales en cumplimiento de la SCP organizacional de la cuenta AWS (`057122764582`) — originalmente diseñado para `sa-east-1` y totalmente portable vía `var.aws_region`. Solo el certificado ACM de CloudFront y la Web ACL de WAF (`scope = CLOUDFRONT`) se crean en `us-east-1`, por requisito de AWS.
- **Rationale**: Menor latencia hacia Perú entre las regiones AWS con todos los servicios requeridos; coincide con el diagrama.
- **Alternatives**: `us-east-1` (más barata, +60–80 ms de latencia desde Lima).

## R2. Punto de entrada único (same-origin)

- **Decision**: Una distribución CloudFront con dos orígenes (S3 frontend vía OAC y ALB) y comportamientos por ruta (`/api/*`, `/health`, `/openapi/*`, `/swagger*` → ALB).
- **Rationale**: Elimina CORS y la necesidad de `SameSite=None`; un solo certificado público y una sola Web ACL; el ALB nunca queda expuesto como origen público.
- **Alternatives**: Subdominio `api.` directo al ALB con WAF regional (dos perímetros, CORS y cookies cross-site); API Gateway (descartado por ADR-017).

## R3. Fallback del SPA

- **Decision**: CloudFront Function (*viewer-request*) solo en el comportamiento por defecto: si la URI no contiene `.` en el último segmento, reescribir a `/index.html`.
- **Rationale**: Las *custom error responses* de CloudFront son por distribución y convertirían los `403/404` de la API en `index.html`, rompiendo `ProblemDetails` (FR-003).
- **Alternatives**: Custom error responses (descartado); Lambda@Edge (innecesario y más caro).

```js
// cloudfront-functions/spa-rewrite.js
function handler(event) {
  var req = event.request;
  var last = req.uri.split('/').pop();
  if (req.uri === '/' || last.indexOf('.') === -1) { req.uri = '/index.html'; }
  return req;
}
```

## R4. Protección del origen ALB

- **Decision**: (1) `sg-alb` admite 443 solo desde la *managed prefix list* `com.amazonaws.global.cloudfront.origin-facing`; (2) CloudFront envía `X-Origin-Verify: <valor aleatorio>` y la regla por defecto del *listener* responde `403`, con una regla de prioridad 1 que reenvía al *target group* solo si la cabecera coincide.
- **Rationale**: La lista de prefijos limita a IPs de CloudFront, pero cualquier cliente de CloudFront podría apuntar a nuestro ALB; la cabecera secreta cierra ese hueco.
- **Alternatives**: CloudFront VPC Origins con ALB interno (válido y más limpio; considerar cuando el equipo lo domine en `us-east-2`).

## R5. Ubicación de la instancia EC2 y salida a Internet

- **Decision**: EC2 en subred **privada** con **1 NAT Gateway** (AZ A) + *gateway endpoint* S3.
- **Rationale**: Coherente con el diagrama (EC2 sin exposición pública). El backend necesita salida HTTPS a Culqi, Resend, Google, ECR, SSM, Secrets Manager y CloudWatch.
- **Alternatives**:
  - EC2 en subred pública con IP pública y SG cerrado (ahorra el NAT, ~USD 32–35/mes en `us-east-2` + tráfico, pero expone una IP pública).
  - VPC *interface endpoints* para ECR/SSM/Secrets/Logs (≈ USD 8–10/mes cada uno por AZ; no cubren Culqi/Resend/Google, así que el NAT sigue siendo necesario).

## R6. Tipo de instancia y SO

- **Decision**: `t3.small` x86_64, Amazon Linux 2023, EBS gp3 20 GiB cifrado, IMDSv2 obligatorio con *hop limit* 2.
- **Rationale**: 2 GiB es margen razonable para .NET 10 + workers; x86 evita construir imágenes multi-arquitectura en CI. *Hop limit* 2 permite que el contenedor obtenga credenciales del rol vía IMDSv2.
- **Alternatives**: `t4g.small` (ARM, ~20% más barato; requiere `docker buildx --platform linux/arm64`).

## R7. Base de datos

- **Decision**: RDS PostgreSQL 16, `db.t4g.micro`, Single-AZ, gp3 20 GiB autoescalable, KMS, `rds.force_ssl=1`, backups 7 días, *deletion protection*, *Performance Insights* (7 días gratis). Usuario maestro gestionado por RDS en Secrets Manager (`manage_master_user_password = true`); la aplicación usa `dmgotravel_app`.
- **Rationale**: PostgreSQL 16 = versión usada en CI y local. Separar usuario maestro y de aplicación limita el impacto de una fuga.
- **Alternatives**: Aurora PostgreSQL Serverless v2 (mayor coste mínimo); Multi-AZ (evolución).

## R8. Migraciones EF Core

- **Decision**: v1 usa `Database__AutoMigrateOnStartup=true` (ya soportado en `Program.cs`). Antes de cada despliegue con migraciones nuevas se toma un *snapshot* manual de RDS.
- **Rationale**: Con una sola instancia no hay carrera entre réplicas; reutiliza código existente.
- **Alternatives**: `dotnet ef migrations bundle` ejecutado por SSM antes de cambiar el contenedor (recomendado al pasar a Auto Scaling Group).

## R9. Multimedia en S3

- **Decision**: Nuevo `S3MediaStorage : IMediaStorage` en `DMGoTravel.Infrastructure/Integrations/` con `AWSSDK.S3`; opciones `S3Media:{BucketName, Region, KeyPrefix}`; `Media:Provider = Local | S3` (por defecto `Local`). `ReadAsync` devuelve `null` ante `NoSuchKey` (`404`). `ContentType` se guarda como metadato del objeto. Credenciales por la cadena por defecto (rol de instancia).
- **Rationale**: El puerto existente ya abstrae el almacenamiento; la API sigue sirviendo `/api/v1/media/{id}` y aplicando la regla de publicación (`012`) sin URLs prefirmadas.
- **Alternatives**: URLs prefirmadas o CloudFront con OAC para multimedia (más eficiente; rompe el control de publicación en el backend; evolución).

## R10. Inyección de secretos

- **Decision**: Un secreto JSON `dmgotravel/prod/api` cuyas claves son exactamente los nombres de variables de entorno .NET (`Jwt__PrivateKeyPem`, …). `deploy.sh` ejecuta `aws secretsmanager get-secret-value`, lo convierte con `jq` a `KEY=VALUE` en `/run/dmgotravel/api.env` (`tmpfs`, `chmod 600`), arranca el contenedor con `--env-file` y borra el archivo.
- **Rationale**: Cero cambios en el código de configuración; los secretos nunca tocan disco persistente ni Git.
- **Alternatives**: Proveedor de configuración `AWSSDK.Extensions.NETCore.Setup` / `Amazon.Extensions.Configuration.SystemsManager` dentro de la app (acopla el arranque a AWS); SSM Parameter Store SecureString (también válido y más barato; Secrets Manager elegido por el diagrama y por la rotación gestionada de RDS).
- **Nota**: `docker --env-file` no admite valores multilínea. `Jwt__PrivateKeyPem` se guarda en una sola línea con `\n` escapados; `JwtKeyProvider` ya normaliza `\\n` y `\\r\\n` a saltos de línea reales, así que no hace falta cambiar código.

## R11. CI/CD

- **Decision**: Nuevo workflow `deploy-aws.yml` disparado por `workflow_run` del workflow `DMGOTRAVEL CI` (rama `main`, conclusión `success`) y por `workflow_dispatch` (input `image_tag` para *rollback*). Usa `aws-actions/configure-aws-credentials@v4` con `role-to-assume` (OIDC), `aws-actions/amazon-ecr-login@v2`, entorno GitHub `production` con aprobación opcional.
- **Rationale**: Reutiliza `ci.yml` como puerta de calidad; OIDC elimina access keys; `workflow_dispatch` permite *rollback* sin reconstruir.
- **Alternatives**: CodePipeline/CodeDeploy (más piezas); SSH desde Actions (descartado: sin SSH público).
- **Trust policy** del rol: `token.actions.githubusercontent.com:aud = sts.amazonaws.com` y `sub` ∈ {`repo:<org>/<repo>:environment:production`}.

## R12. Despliegue del contenedor y rollback automático

- **Decision**: `deploy.sh <sha>`: `docker pull` → guardar SHA actual en `/opt/dmgotravel/current` → `docker stop/rm dmgotravel-api` → `docker run` nuevo → sondear `http://localhost:8080/health` hasta 120 s → si falla, relanzar el SHA anterior y salir con código ≠ 0 (el paso de GitHub falla).
- **Rationale**: Simple y verificable con una instancia; corte de pocos segundos aceptable en v1 (el ALB devuelve 502/503 brevemente).
- **Alternatives**: *Blue/green* con dos contenedores en puertos distintos y cambio de *target* (cero cortes; evolución), CodeDeploy.

## R13. IP real del cliente y HTTPS

- **Decision**: Configurar `ForwardedHeadersOptions.ForwardLimit = 2` (cliente → CloudFront → ALB) manteniendo `KnownProxies/KnownIPNetworks` vacíos, aceptable porque EC2 solo recibe tráfico del ALB y el ALB solo de CloudFront.
- **Rationale**: Con `ForwardLimit = 1` (por defecto) `RemoteIpAddress` sería la IP del borde de CloudFront. `X-Forwarded-Proto` lo fija el ALB a `https` (CloudFront → ALB por HTTPS), así que `UseHttpsRedirection` no genera bucles.
- **Alternatives**: Leer `CloudFront-Viewer-Address` mediante *origin request policy* (más explícito; requiere middleware propio).

## R14. Cookies y CORS

- **Decision**: `AuthCookies__SameSite=Lax`, `Cors__AllowedOrigins__0=https://dmgotravel.com`, `VITE_API_BASE_URL=` (vacío) en el build de producción.
- **Rationale**: Same-origin; `Lax` protege contra CSRF cross-site manteniendo el flujo de retorno de Google OAuth (navegación GET de nivel superior).

## R15. WAF

- **Decision**: Web ACL con `AWSManagedRulesCommonRuleSet` (override `SizeRestrictions_BODY` a `Count` para `/api/v1/admin/*/images`), `KnownBadInputsRuleSet`, `AmazonIpReputationList`, *rate-based* global (1 000/5 min/IP) y para `/api/v1/auth/` (100/5 min/IP). Rutas `/api/v1/webhooks/*` excluidas de reglas que inspeccionan cuerpo si provocan falsos positivos (validar en modo `Count` 1 semana).
- **Rationale**: Protección base de bajo coste (USD 5/ACL + 1/regla + 0,60/millón de peticiones).

## R16. Infraestructura como código

- **Decision**: Terraform en `infra/terraform/` con módulos `network`, `edge` (CloudFront, WAF, ACM us-east-1, Route 53), `compute` (ALB, EC2, IAM), `data` (RDS, KMS), `storage` (buckets), `observability`, `cicd` (ECR, OIDC provider, rol GitHub). Estado remoto en S3 con bloqueo nativo (`use_lockfile = true`) creado en un *bootstrap* manual.
- **Rationale**: Declarativo, revisable en PR, reproducible para un `staging`.
- **Alternatives**: AWS CDK (C#/TypeScript), CloudFormation. Cambiar la herramienta no altera la especificación.

## R17. Coste orientativo (a validar en AWS Pricing Calculator)

Principales costes fijos mensuales en `us-east-2` (sin capa gratuita, valores aproximados, pueden variar):

| Recurso | Orden de magnitud |
|---|---|
| NAT Gateway (1) | USD 35–50 + tráfico |
| ALB | USD 20–30 |
| EC2 `t3.small` + EBS 20 GiB | USD 20–30 |
| RDS `db.t4g.micro` + 20 GiB | USD 20–30 |
| WAF (1 ACL + ~5 reglas) | USD 10–15 + peticiones |
| Secrets Manager, Route 53, CloudWatch, ECR, S3, CloudFront | USD 5–15 con tráfico bajo |

Optimizaciones: capa gratuita de 12 meses (EC2/RDS micro), EC2 en subred pública sin NAT (R5), Savings Plans/Reserved Instances.
