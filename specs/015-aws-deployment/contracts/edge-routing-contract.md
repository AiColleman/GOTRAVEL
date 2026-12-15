# Contract: Enrutamiento perimetral (CloudFront + WAF + ALB)

**Feature**: `015-aws-deployment` | **Consumidores**: Terraform `modules/edge` y `modules/compute`, frontend, proveedores de webhooks

## 1. Orígenes

| Id | Tipo | Dominio | Protocolo | Cabeceras personalizadas |
|---|---|---|---|---|
| `s3-frontend` | S3 REST + OAC | `<bucket>.s3.us-east-2.amazonaws.com` | HTTPS (sigv4) | — |
| `alb-api` | Custom | `origin-api.dmgotravel.com` | `https-only`, TLSv1.2, read timeout 60 s, keep-alive 5 s | `X-Origin-Verify: <secreto>` |

## 2. Comportamientos (orden de evaluación)

| # | Path pattern | Origen | Métodos | Cache policy | Origin request policy | Funciones | Compresión |
|---|---|---|---|---|---|---|---|
| 1 | `/api/*` | `alb-api` | GET, HEAD, OPTIONS, PUT, POST, PATCH, DELETE | `Managed-CachingDisabled` | `Managed-AllViewerExceptHostHeader` | — | Sí |
| 2 | `/health` | `alb-api` | GET, HEAD | `Managed-CachingDisabled` | `Managed-AllViewerExceptHostHeader` | — | Sí |
| 3 | `/openapi/*` | `alb-api` | GET, HEAD | `Managed-CachingDisabled` | `Managed-AllViewerExceptHostHeader` | — | Sí |
| 4 | `/swagger*` | `alb-api` | GET, HEAD | `Managed-CachingDisabled` | `Managed-AllViewerExceptHostHeader` | — | Sí |
| 5 | `/assets/*` | `s3-frontend` | GET, HEAD | `Managed-CachingOptimized` | — | — | Sí |
| Default | `*` | `s3-frontend` | GET, HEAD | `Managed-CachingOptimized` | — | `spa-rewrite` (viewer-request); `www-redirect` si host = `www.` | Sí |

Todos: `viewer_protocol_policy = redirect-to-https`; *response headers policy* `dmgotravel-security-headers`.

> [!IMPORTANT]
> No configurar `custom_error_response` para 403/404 a nivel de distribución (rompería `ProblemDetails` de la API — FR-003).

### Cabeceras que deben llegar al backend (verificadas por `AllViewerExceptHostHeader`)

`Authorization`, `Cookie`, `Content-Type`, `Idempotency-Key`, `X-Correlation-Id`, `X-Provider-Signature` (Culqi), `Svix-Id`, `Svix-Timestamp`, `Svix-Signature` (Resend), *query strings* completos. CloudFront añade `X-Forwarded-For`; el ALB añade la IP de CloudFront y fija `X-Forwarded-Proto: https`.

## 3. Response headers policy `dmgotravel-security-headers`

| Cabecera | Valor |
|---|---|
| `Strict-Transport-Security` | `max-age=31536000; includeSubDomains; preload` |
| `X-Content-Type-Options` | `nosniff` (override = false; la API ya la envía) |
| `Referrer-Policy` | `strict-origin-when-cross-origin` |
| `X-Frame-Options` | `DENY` |
| `Content-Security-Policy` | `default-src 'self'; script-src 'self' https://checkout.culqi.com https://js.culqi.com; frame-src https://checkout.culqi.com; img-src 'self' data: https:; connect-src 'self' https://api.culqi.com; style-src 'self' 'unsafe-inline'; font-src 'self' data:` — **validar contra el checkout de Culqi en staging antes de activar en modo bloqueo** |

## 4. Cabeceras de caché que publica el pipeline en S3

| Objeto | `Cache-Control` |
|---|---|
| `index.html` | `no-cache, no-store, must-revalidate` |
| `assets/*` (con hash Vite) | `public, max-age=31536000, immutable` |
| Otros estáticos de `public/` (imágenes, favicon, robots) | `public, max-age=86400` |

Tras cada despliegue se invalida `/index.html` (y `/` ) en CloudFront.

## 5. WAF (Web ACL `dmgotravel-prod-edge`, scope CLOUDFRONT)

| Prioridad | Regla | Acción |
|---|---|---|
| 0 | `AWSManagedRulesAmazonIpReputationList` | Block |
| 1 | `AWSManagedRulesKnownBadInputsRuleSet` | Block |
| 2 | `AWSManagedRulesCommonRuleSet` (override `SizeRestrictions_BODY` → Count) | Block |
| 3 | Rate-based `/api/v1/auth/` 100 req / 5 min / IP | Block |
| 4 | Rate-based global 1 000 req / 5 min / IP | Block |
| — | Default | Allow |

Puesta en marcha: todas las reglas en `Count` durante la primera semana; revisar *sampled requests* (especialmente `/api/v1/webhooks/*` y subidas de imágenes) y pasar a `Block`.

## 6. ALB

| Listener | Regla | Acción |
|---|---|---|
| HTTP :80 | default | Redirect 301 → HTTPS :443 |
| HTTPS :443 | prioridad 1: `http-header X-Origin-Verify = <secreto>` | Forward → TG `dmgotravel-prod-api` (HTTP :8080) |
| HTTPS :443 | default | Fixed response `403` texto `Forbidden` |

## 7. URLs públicas que deben registrarse en terceros

| Proveedor | Configuración | Valor |
|---|---|---|
| Culqi | Webhook | `https://dmgotravel.com/api/v1/webhooks/culqi` |
| Resend | Webhook | `https://dmgotravel.com/api/v1/webhooks/resend` |
| Resend | Dominio remitente | Registros SPF/DKIM/DMARC en Route 53 |
| Google Cloud Console | Authorized redirect URI | `https://dmgotravel.com/acceso` |
| Google Cloud Console | Authorized JavaScript origin | `https://dmgotravel.com` |
