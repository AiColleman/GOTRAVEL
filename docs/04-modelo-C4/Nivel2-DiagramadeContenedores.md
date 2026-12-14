# Nivel 2 · Diagrama de contenedores

> **Proyecto:** DMGOTRAVEL (`https://dmgotravell.lat`)  
> **Modelo:** C4 · Nivel 2 de 4 · **Topología:** AWS Edge Global (`us-east-1`) + Región `us-east-2` (`ADR-020`)

---

## 1. Objetivo

Abrir la caja **DMGOTRAVEL** del [Nivel 1](Nivel1-DiagramadeContextodelSistema.md) y mostrar sus **contenedores ejecutables y almacenes de datos**: la aplicación web SPA, la API del monolito modular y la base de datos transaccional PostgreSQL 16 en Amazon RDS, junto con el perímetro unificado de CloudFront + AWS WAF y sus comunicaciones con sistemas externos.

| Aspecto | Descripción |
|---|---|
| **Pregunta que responde** | ¿De qué aplicaciones y almacenes de datos se compone DMGOTRAVEL en producción y cómo se comunican de forma segura? |
| **Audiencia** | Arquitectos de software, desarrolladores y equipo de operaciones/DevSecOps. |
| **Nivel anterior** | [`Nivel1-DiagramadeContextodelSistema.md`](Nivel1-DiagramadeContextodelSistema.md) |
| **Siguiente nivel** | [`Nivel3-Diagrama-de-Componentes.md`](Nivel3-Diagrama-de-Componentes.md) |
| **Vista de infraestructura asociada** | [`../02-arquitectura/arquitectura-de-despliegue.md`](../02-arquitectura/arquitectura-de-despliegue.md) |

---

## 2. Diagrama

![Diagrama de contenedores de DMGOTRAVEL](../../img/nivel2-contenedores-dmgotravel.png)

El límite del sistema **DMGOTRAVEL** agrupa tres contenedores propios: la **Aplicación Web (SPA)**, la **API DMGOTRAVEL (Monolito Modular)** y la **Base de Datos del Negocio (PostgreSQL 16.16 en Amazon RDS)**. El tráfico externo ingresa por un único dominio HTTPS (`https://dmgotravell.lat`) gobernado por **Amazon Route 53 + Amazon CloudFront + AWS WAF**, eliminando problemas *cross-site* entre frontend y backend (*same-origin*).

---

## 3. Contenedores del sistema

| Contenedor | Tecnología e infraestructura AWS (`ADR-020`) | Responsabilidad arquitectónica | Datos que gestiona |
|---|---|---|---|
| **Aplicación Web (SPA)** | **React 19 + TypeScript 5.8 + Vite 6**. Compilado estático alojado en bucket privado **Amazon S3** (`dmgotravel-prod-frontend-*`) y distribuido exclusivamente vía **Amazon CloudFront con OAC (SigV4)**. | Renderiza en el navegador el catálogo turístico, insignias **«En Tendencia»**, hoteles aliados, movilidad informativa, autenticación local/Google, flujo de reserva combinada, checkout Culqi, voucher turístico con QR, perfil y panel administrativo completo (comercial, reportes, auditoría e infraestructura). | Estado efímero de UI, filtros y formularios; consume `/api/v1/*` en el mismo origen (`VITE_API_BASE_URL=""`). Jamás actúa como fuente de verdad de precios, cupos, estados o permisos. |
| **API DMGOTRAVEL (Monolito Modular)** | **ASP.NET Core 10 Minimal APIs / C# (.NET 10)**; Clean Architecture + CQRS (MediatR, FluentValidation, EF Core 10 / Npgsql 10). Desplegado como contenedor Docker en **Amazon EC2 privada (`t3.small`, AL2023, `:8080`)** detrás de **Application Load Balancer HTTPS `:443`**. | Expone la API REST `/api/v1` y `/health`, autentica (JWT RS256 + cookies `HttpOnly SameSite=Lax`), autoriza por rol/propiedad, ejecuta transacciones ACID entre los 9 módulos de negocio, genera PDFs vectoriales con QR firmado, aplica caché/rate-limiting/trending en memoria (`ADR-019`) y ejecuta `BackgroundService` + *Transactional Outbox* en proceso (`ADR-018`). | Reglas e invariantes de identidad, catálogo, hoteles, movilidad, reservas, pagos, reembolsos, vouchers, notificaciones, reportes y auditoría. Cero almacenamiento de PAN/CVV y cero estado persistente en disco local de EC2. |
| **Base de Datos del Negocio** | **PostgreSQL `16.16`** gestionado en **Amazon RDS** (`db.t4g.micro`, subredes privadas aisladas de datos, `PubliclyAccessible=false`, cifrado en reposo **AWS KMS** y TLS obligatorio `rds.force_ssl=1`). | Única fuente de verdad transaccional del negocio. Garantiza atomicidad en reservas simples y compuestas, control de concurrencia optimista (`RowVersion`), deduplicación de webhooks/idempotencia, cola *Transactional Outbox* y bitácora *append-only*. | Cuentas, perfiles y `RefreshToken`; ofertas, salidas y movilidad; hoteles, habitaciones e inventario por noche; reservas y *snapshots* históricos; pagos, intentos, reembolsos y `ProcessedWebhookEvent`; entregas de correo, exportaciones CSV, `AuditLog` y anillos de Data Protection. |

### Componentes perimetrales y servicios AWS de soporte

| Servicio AWS | Rol respecto a los contenedores |
|---|---|
| **Amazon Route 53 + CloudFront + AWS WAF** | Punto de entrada único (`https://dmgotravell.lat` y redirección `301` desde `www`). CloudFront sirve `/*` y `/assets/*` desde S3 Frontend (con función `www-redirect` / `spa-rewrite`) y enruta `/api/*`, `/health`, `/openapi/*` y `/swagger*` sin caché hacia el ALB HTTPS `:443` inyectando la cabecera secreta `X-Origin-Verify`. |
| **Amazon S3 (Multimedia)** | Bucket privado (`dmgotravel-prod-media-*`) con *Block Public Access* total. Consumido únicamente por la API mediante el rol IAM de instancia EC2 (IMDSv2) a través del adaptador `S3MediaStorage` (`IMediaStorage`). |
| **AWS Secrets Manager + KMS** | Custodia fuera de Git e imagen Docker el secreto `dmgotravel/prod/api` (cadena RDS, clave privada RSA JWT, credenciales Culqi, Resend y Google OAuth), inyectado en `/run/dmgotravel/api.env` (`tmpfs`) y destruido con `shred` tras iniciar el contenedor. |
| **Amazon CloudWatch + SNS** | Centraliza logs de consola del contenedor en `/dmgotravel/prod/api` (driver `awslogs`, retención 30 días) y evalúa 8 alarmas operativas sobre ALB, EC2 y RDS. |

---

## 4. Relaciones y protocolos de comunicación

| Origen | Destino | Propósito | Protocolo / Mecanismo |
|---|---|---|---|
| **Usuarios (Navegador)** | **Perímetro CloudFront + WAF** | Navegación del SPA y llamadas a `/api/v1/*` sobre un único origen público. | HTTPS (TLS 1.2/1.3, HTTP/2 y HTTP/3) |
| **CloudFront + WAF** | **Aplicación Web (S3 Frontend)** | Lectura privada de artefactos estáticos del SPA (`index.html`, `/assets/*`). | HTTPS + Origin Access Control (`SigV4`) |
| **CloudFront + WAF** | **API DMGOTRAVEL (vía ALB)** | Reenvío sin caché de `/api/*` y `/health` hacia el contenedor en `:8080`. | HTTPS `:443` (`X-Origin-Verify`) → HTTP `:8080` en VPC |
| **Aplicación Web (SPA)** | **API DMGOTRAVEL** | Relación lógica *same-origin*: consultas de catálogo/tendencias, login, reservas, pagos, vouchers y administración. | HTTPS / REST / JSON (`Cookie` + `Authorization` + `Idempotency-Key`) |
| **API DMGOTRAVEL** | **Base de Datos (Amazon RDS)** | Lecturas optimizadas, transacciones ACID (`IUnitOfWork`), bloqueos `RowVersion` y sondeo Outbox. | TCP `5432` con TLS obligatorio (`SSL Mode=Require`) · EF Core 10 / Npgsql |
| **Navegador / API** | **Google Identity** | Redirección OAuth 2.0 con PKCE (`/acceso`) e intercambio servidor-a-servidor del código de autorización. | HTTPS / OAuth 2.0 & OIDC |
| **API DMGOTRAVEL** | **Culqi** | Creación de cargos y ejecución de reembolsos administrativos fuera de la transacción SQL de inventario. | HTTPS / REST (`CulqiHttpPaymentGateway`, `CulqiHttpRefundGateway`) |
| **Culqi** | **API DMGOTRAVEL** | Notificación asíncrona de eventos de pago a `/api/v1/webhooks/culqi`. | HTTPS / Webhook + validación HMAC-SHA256 |
| **API DMGOTRAVEL** | **Resend** | Despacho asíncrono de correos desde `notificaciones@dmgotravell.lat` tras commit en PostgreSQL. | HTTPS / REST (`ResendHttpEmailSender`) |
| **Resend** | **API DMGOTRAVEL** | Notificación de entregas, retrasos, rebotes o quejas a `/api/v1/webhooks/resend`. | HTTPS / Webhook Svix firmado |
| **API DMGOTRAVEL** | **Amazon S3 (Multimedia)** | Escritura, lectura y borrado de imágenes bajo `media/*`. | HTTPS / AWS SDK (`S3MediaStorage` vía Gateway VPC Endpoint S3) |

---

## 5. Decisiones arquitectónicas reflejadas en este nivel

| Decisión | Alternativa descartada | Justificación técnica y operativa |
|---|---|---|
| **Monolito modular en un único contenedor Docker.** | Microservicios distribuidos o funciones serverless por módulo. | Permite transacciones ACID locales entre `Reservations`, `Catalog` y `Hotels`, cero latencia de red interna y menor costo operativo (`p95 = 219.54 ms` con `2,000 VUs` medidos en producción). |
| **Dominio unificado *same-origin* detrás de CloudFront.** | Subdominios separados en Vercel + Render. | Elimina preflights CORS innecesarios, habilita cookies `SameSite=Lax` seguras y concentra TLS, caché CDN y WAF en un solo borde global (`ADR-020`). |
| **Workers `BackgroundService` + Outbox en PostgreSQL (`InProcess`).** | Servicio externo obligatorio de colas o Hangfire adicional en v1. | Con una instancia EC2, el despacho en proceso sobre tablas *Transactional Outbox* evita infraestructura ociosa; los puertos `IMessageBusPublisher` y consumidores RabbitMQ (`ADR-018`) ya están implementados para escalar horizontalmente cuando se requiera. |
| **Caché, Rate Limiting y Trending en memoria con puerto Redis (`ADR-019`).** | ElastiCache obligatorio desde el día 1. | `MemoryPublicReadCache`, `DistributedRateLimiter` y `MemoryTrendingTracker` entregan sub-milisegundo en instancia única y conmutan por configuración (`Caching:Provider=Redis`) sin tocar `Application` ni `Domain`. |
| **Sin API Gateway adicional (`ADR-017`).** | Amazon API Gateway delante del ALB. | CloudFront + AWS WAF + ALB cubren enrutamiento por path, protección DDoS/WAF, TLS y *health checks* sin añadir un salto extra de latencia y facturación. |

---

## 6. Seguridad entre contenedores (defensa en profundidad)

| Tramo | Controles activos en producción |
|---|---|
| **Navegador → CloudFront** | HTTPS obligatorio (`redirect-to-https`), certificado ACM renovado automáticamente, HSTS (`max-age=31536000; includeSubDomains; preload`), `X-Frame-Options: DENY`, `X-Content-Type-Options: nosniff`, `Referrer-Policy` y 5 reglas AWS WAFv2 (reputación IP, inputs maliciosos, OWASP Common y *rate limiting* global y en `/api/v1/auth/`). |
| **CloudFront → S3 Frontend** | Bucket con *Block Public Access* completo (`403` ante acceso directo) y política restringida a `cloudfront.amazonaws.com` con condición `AWS:SourceArn` de la distribución (`EBRJKV01W17O0`). |
| **CloudFront → ALB → EC2** | `sg-alb` acepta `443/TCP` únicamente desde el *managed prefix list* oficial de CloudFront (`pl-b6a144df`) y exige `X-Origin-Verify` (`403` por defecto); `sg-ec2` acepta `8080/TCP` exclusivamente desde `sg-alb`, **sin puerto 22 ni llaves SSH** (operación exclusiva por AWS Systems Manager). |
| **EC2 → Amazon RDS** | `sg-rds` acepta `5432/TCP` solo desde `sg-ec2`; subredes de datos sin ruta a Internet (`PubliclyAccessible=false`), cifrado KMS y `rds.force_ssl=1`. |
| **EC2 → S3 Multimedia y Secrets Manager** | Credenciales temporales vía rol IAM de instancia sobre **IMDSv2 obligatorio** (`http_tokens=required`, `hop_limit=2`), acotadas al prefijo `media/*` y al ARN exacto del secreto `dmgotravel/prod/api`. |
