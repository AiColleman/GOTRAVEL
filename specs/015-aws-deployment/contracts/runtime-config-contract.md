# Contract: Configuración de ejecución del contenedor (`dmgotravel-api`)

**Feature**: `015-aws-deployment` | **Consumidores**: `deploy/ec2/deploy.sh`, `DMGoTravel.Api`, Terraform (`modules/secrets`)

El contenedor recibe **toda** su configuración por variables de entorno con la convención .NET `Seccion__Clave`. Ningún valor de esta tabla se hornea en la imagen Docker.

## 1. Origen de cada variable

- **SECRET** → clave JSON en AWS Secrets Manager `dmgotravel/prod/api`. El nombre de la clave JSON es exactamente el nombre de la variable.
- **STATIC** → definido en `deploy.sh` (o en un archivo no sensible `/opt/dmgotravel/api.static.env` generado por `user-data` desde outputs de Terraform).

| Variable | Origen | Obligatoria | Valor / formato producción |
|---|---|---|---|
| `ASPNETCORE_ENVIRONMENT` | STATIC | Sí | `Production` |
| `ASPNETCORE_HTTP_PORTS` | imagen | Sí | `8080` (ya en `Dockerfile`) |
| `ConnectionStrings__DefaultConnection` | SECRET | Sí | `Host=<rds-endpoint>;Port=5432;Database=dmgotravel;Username=dmgotravel_app;Password=<pwd>;SSL Mode=Require;Trust Server Certificate=false` |
| `Database__AutoMigrateOnStartup` | STATIC | Sí | `true` (v1, instancia única) |
| `Jwt__PrivateKeyPem` | SECRET | Sí | PEM PKCS#8 RSA en **una línea** con `\n` escapados |
| `Jwt__Issuer` | STATIC | Sí | `DMGoTravel.Api` |
| `Jwt__Audience` | STATIC | Sí | `DMGoTravel.Client` |
| `Culqi__PublicKey` | SECRET | Sí | `pk_live_...` / `pk_test_...` |
| `Culqi__SecretKey` | SECRET | Sí | `sk_live_...` / `sk_test_...` |
| `Culqi__WebhookSecret` | SECRET | Sí | — (la API no arranca si falta o es de ejemplo) |
| `Resend__ApiKey` | SECRET | Sí | `re_...` |
| `Resend__WebhookSecret` | SECRET | Sí | `whsec_...` |
| `Resend__FromEmail` | STATIC | Sí | `DM GO TRAVEL <notificaciones@dmgotravel.com>` (dominio verificado en Resend) |
| `Resend__FrontendBaseUrl` | STATIC | Sí | `https://dmgotravel.com` |
| `GoogleOAuth__ClientId` | SECRET | Sí | `<id>.apps.googleusercontent.com` |
| `GoogleOAuth__ClientSecret` | SECRET | Sí | — |
| `GoogleOAuth__RedirectUri` | STATIC | Sí | `https://dmgotravel.com/acceso` |
| `GoogleOAuth__FrontendBaseUrl` | STATIC | Sí | `https://dmgotravel.com` |
| `Cors__AllowedOrigins__0` | STATIC | Sí | `https://dmgotravel.com` |
| `Cors__AllowedOrigins__1` | STATIC | No | `https://www.dmgotravel.com` (si no se redirige www) |
| `AuthCookies__SameSite` | STATIC | Sí | `Lax` |
| `Media__Provider` | STATIC | Sí | `S3` |
| `S3Media__BucketName` | STATIC | Sí si `S3` | `dmgotravel-prod-media-<account>` (output Terraform) |
| `S3Media__Region` | STATIC | Sí si `S3` | `us-east-2` |
| `S3Media__KeyPrefix` | STATIC | No | `media/` |
| `Caching__Provider` | STATIC | Sí | `Memory` |
| `Messaging__Provider` | STATIC | Sí | `InProcess` |
| `AdminBootstrap__Email` / `__Password` / `__FullName` | SECRET | Solo 1er arranque | Contraseña ≥ 12 caracteres; retirar del secreto tras crear la cuenta |
| `AWS_REGION` | STATIC | Sí | `us-east-2` |

**Prohibidas en producción**: `AWS_ACCESS_KEY_ID`, `AWS_SECRET_ACCESS_KEY` (las credenciales vienen del rol de instancia vía IMDSv2), cualquier `R2__*` (obsoleto por ADR-020), `Redis__*` y `RabbitMq__*` mientras los proveedores sean `Memory`/`InProcess`.

## 2. Ejemplo del secreto (estructura, valores ficticios)

```json
{
  "ConnectionStrings__DefaultConnection": "Host=dmgotravel-prod-db.xxxx.us-east-2.rds.amazonaws.com;Port=5432;Database=dmgotravel;Username=dmgotravel_app;Password=CHANGE_ME;SSL Mode=Require",
  "Jwt__PrivateKeyPem": "-----BEGIN PRIVATE KEY-----\\nMIIE...\\n-----END PRIVATE KEY-----",
  "Culqi__PublicKey": "pk_test_CHANGE_ME",
  "Culqi__SecretKey": "sk_test_CHANGE_ME",
  "Culqi__WebhookSecret": "CHANGE_ME",
  "Resend__ApiKey": "re_CHANGE_ME",
  "Resend__WebhookSecret": "whsec_CHANGE_ME",
  "GoogleOAuth__ClientId": "CHANGE_ME.apps.googleusercontent.com",
  "GoogleOAuth__ClientSecret": "CHANGE_ME"
}
```

## 3. Garantías del contenedor

| Garantía | Verificación |
|---|---|
| Escucha HTTP en `0.0.0.0:8080` | `curl -fsS http://localhost:8080/health` en la instancia |
| `GET /health` → `200` si PostgreSQL responde; `503` si no | *Health check* del ALB |
| Logs a stdout/stderr (consola) sin secretos | Grupo `/dmgotravel/prod/api` |
| Sin estado local persistente (Data Protection en PostgreSQL, multimedia en S3) | Reemplazar contenedor y repetir login + `GET /api/v1/media/{id}` |
| Respeta `X-Forwarded-For` (2 saltos) y `X-Forwarded-Proto` | Auditoría registra IP de cliente real |
| Falla en arranque si falta un secreto obligatorio | Guardas existentes (`Jwt`, webhooks) + nuevo guardia `S3Media:BucketName` |

## 4. Cuerpo de `/health` esperado en v1 AWS

```json
{
  "status": "healthy",
  "service": "DMGoTravel.Api",
  "version": "0.1.0-alpha",
  "timestamp": "2026-12-10T00:00:00Z",
  "dependencies": {
    "postgres":  { "status": "healthy" },
    "cache":     { "provider": "Memory",    "status": "healthy" },
    "messaging": { "provider": "InProcess", "status": "healthy" }
  }
}
```
