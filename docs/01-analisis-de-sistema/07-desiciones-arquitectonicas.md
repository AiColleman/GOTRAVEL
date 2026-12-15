# 07. Decisiones arquitectónicas

## Propósito

Este documento registra las decisiones arquitectónicas principales de **DMGOTRAVEL**.

Una decisión arquitectónica debe ser consistente con:

- requisitos funcionales;
- atributos de calidad;
- restricciones;
- drivers arquitectónicos;
- documentación de arquitectura;
- futuras especificaciones generadas mediante Spec-Driven Development.

---

# ADR-001 — Monolito Modular con ASP.NET Core

**Estado:** Aceptada.

**Decisión:** El backend se implementará como un **Monolito Modular** utilizando ASP.NET Core.

**Drivers:** DA01, DA09, DA10.

### Justificación

- menor complejidad operativa inicial;
- un único despliegue;
- comunicación interna de baja latencia;
- transacciones más sencillas;
- permite modularidad sin introducir infraestructura distribuida.

### Consecuencias

- todos los módulos comparten el proceso de despliegue;
- un fallo grave del proceso puede afectar a todos los módulos;
- los límites modulares deben respetarse explícitamente;
- una futura extracción a microservicios será una decisión posterior, no un objetivo inmediato.

---

# ADR-002 — Clean Architecture

**Estado:** Aceptada.

**Decisión:** La solución utilizará las capas:

```text
Domain
Application
Infrastructure
Presentation
```

**Drivers:** DA03, DA05, DA09.

### Regla de dependencia

Las dependencias deben apuntar hacia el núcleo.

```text
Presentation ----\
                  -> Application -> Domain
Infrastructure --/
```

`Domain` no dependerá de EF Core, ASP.NET Core, Culqi, Resend, R2 ni proveedores de hosting.

---

# ADR-003 — CQRS con MediatR

**Estado:** Aceptada.

**Decisión:** Los casos de uso se organizarán utilizando Commands y Queries con MediatR.

**Drivers:** DA02, DA09.

### Justificación

CQRS se utilizará para:

- separar operaciones de lectura y escritura;
- representar casos de uso explícitos;
- centralizar validaciones;
- facilitar pruebas;
- facilitar optimizaciones de lectura sin mezclar lógica de mutación.

### Consecuencia

No se utilizará CQRS para crear infraestructura distribuida ni buses externos en la primera versión.

---

# ADR-004 — PostgreSQL con Supabase

**Estado:** Parcialmente *Superseded* por ADR-020 (se mantiene PostgreSQL + EF Core + Npgsql; el proveedor pasa de Supabase a Amazon RDS).

**Decisión:** La base de datos será PostgreSQL, alojada inicialmente en Supabase.

**Drivers:** DA05, DA08, DA10.

### Implementación

```text
PostgreSQL
Entity Framework Core
Npgsql
EF Core Migrations
```

### Justificación

- soporte ACID;
- transacciones;
- bloqueo y control de concurrencia;
- restricciones e índices;
- ecosistema sólido con .NET.

### Exclusión

SQL Server no forma parte de la arquitectura inicial.

---

# ADR-005 — Hangfire para trabajos en segundo plano

**Estado:** Aceptada.

**Decisión:** Se utilizará Hangfire para trabajos persistentes y programados.

**Drivers:** DA06, DA07.

### Casos iniciales

- cancelación automática de reservas vencidas;
- reintentos controlados;
- tareas de notificación que requieran ejecución diferida.

### Reglas

- los trabajos deben ser idempotentes;
- el Dashboard debe protegerse;
- los trabajos utilizarán persistencia compatible con PostgreSQL.

> **Nota de implementación (v1):** En la implementación real se optó por `BackgroundService` (`IHostedService`) nativos de .NET (`ReservationExpiryWorker`, `NotificationDispatchWorker`, `PendingAuditRecoveryWorker`, `IdempotencyCleanupService`, `ExportCleanupService`) apoyados en tablas persistentes de PostgreSQL (*Transactional Outbox*), cumpliendo las mismas garantías de idempotencia y durabilidad sin añadir la dependencia de Hangfire en v1.

---

# ADR-006 — Cloudflare R2 para multimedia

**Estado:** *Superseded* por ADR-020 (multimedia en Amazon S3 privado; se conservan las consecuencias de backend stateless y metadatos en PostgreSQL).

**Decisión:** Las imágenes y archivos del catálogo se almacenarán fuera del backend, en Cloudflare R2.

**Drivers:** DA01, DA02.

### Consecuencias

- el contenedor backend permanece stateless;
- se reduce dependencia del disco local;
- se requiere validación de uploads;
- PostgreSQL almacena metadatos y referencias, no el archivo binario principal.

---

# ADR-007 — Culqi como pasarela de pago

**Estado:** Aceptada.

**Decisión:** Culqi será la pasarela de pago inicial.

**Drivers:** DA03, DA04, DA05.

### Reglas arquitectónicas

- el backend calcula el monto;
- cada intento se representa mediante un registro de pago;
- se almacenan identificadores externos necesarios;
- los eventos se procesan de forma idempotente;
- los Webhooks se validan según el mecanismo oficial;
- una reserva solo pasa a `confirmed` después de pago validado.

---

# ADR-008 — Resend para correo transaccional

**Estado:** Aceptada.

**Decisión:** Resend será el proveedor inicial para correos transaccionales.

**Drivers:** DA07.

### Reglas

- los intentos de envío deben ser trazables;
- un fallo de correo no revierte un pago confirmado;
- los reintentos no deben producir correos duplicados.

---

# ADR-009 — ASP.NET Core Identity + JWT + Google OAuth 2.0 / OpenID Connect

**Estado:** Aceptada.

**Decisión:** La identidad se administrará con ASP.NET Core Identity; la API utilizará JWT y permitirá autenticación social con Google mediante OAuth 2.0 / OpenID Connect.

**Drivers:** DA03, DA09.

### Consecuencias

- Laravel Sanctum no se utiliza;
- Laravel Socialite no se utiliza;
- no se utilizan sesiones PHP;
- los tokens de DMGOTRAVEL se emiten únicamente después de autenticar correctamente al usuario;
- la política detallada de access tokens, refresh tokens, rotación y revocación se definirá antes de implementar Identity.

> **Nota de implementación (v1):** Para mantener `Domain` libre de dependencias de framework (`BT-01-A02`), el módulo `Identity` se implementó con entidades de dominio propias, hashing seguro (`PasswordHasherService`), JWT RS256 con rotación/detección de reúso de refresh tokens y `GoogleOAuthService` (OAuth 2.0 + PKCE S256), sin acoplar el dominio a `Microsoft.AspNetCore.Identity`.

---

# ADR-010 — Borrado lógico y conservación histórica

**Estado:** Aceptada.

**Decisión:** Usuarios, ofertas y hoteles que deban conservar relaciones históricas utilizarán borrado lógico.

**Drivers:** DA08.

### Implementación conceptual

```text
IsDeleted
DeletedAt
```

o una convención equivalente definida por el modelo de datos.

Los filtros globales de EF Core podrán utilizarse donde sea apropiado.

---

# ADR-011 — Snapshots de precios

**Estado:** Aceptada.

**Decisión:** Las reservas almacenarán los precios utilizados en el momento de su creación.

**Drivers:** DA05, DA08.

### Objetivo

Evitar que cambios posteriores en el catálogo modifiquen:

- reservas históricas;
- comprobantes;
- reportes financieros.

---

# ADR-012 — Frontend React + TypeScript + Vite en Vercel

**Estado:** Parcialmente *Superseded* por ADR-020 (se mantiene React + TypeScript + Vite; el hosting pasa de Vercel a Amazon S3 + CloudFront).

**Decisión:** El frontend de DMGOTRAVEL se implementará utilizando **React + TypeScript**, utilizará **Vite** para desarrollo y construcción, y será desplegado inicialmente en **Vercel**.

**Drivers:** DA01, DA02, DA09, DA10.

### Justificación

TypeScript se adopta como lenguaje oficial del frontend para:

- disponer de tipado estático;
- reducir errores de integración;
- mejorar la mantenibilidad;
- facilitar refactorizaciones;
- definir contratos claros con la API;
- mejorar la integración futura con OpenAPI;
- favorecer un desarrollo asistido por IA más consistente.

Vite se utilizará para:

- entorno de desarrollo;
- compilación;
- empaquetado del frontend;
- gestión del flujo de construcción para Vercel.

### Stack frontend

```text
React
TypeScript
Vite
Vercel
```

### Comunicación

La aplicación se comunicará con la API exclusivamente mediante HTTPS.

```text
React + TypeScript
        |
        v
HTTPS / REST / JSON
        |
        v
ASP.NET Core REST API
```

### Restricciones

- no se utilizará JavaScript sin tipado como lenguaje principal del frontend;
- el frontend no accederá directamente a PostgreSQL;
- el frontend no será la fuente oficial de precios o totales financieros.

---

# ADR-013 — Backend Docker en Render

**Estado:** Parcialmente *Superseded* por ADR-020 (se mantiene Docker; el hosting pasa de Render a Amazon EC2 detrás de un Application Load Balancer).

**Decisión:** El backend ASP.NET Core será empaquetado con Docker y desplegado inicialmente en Render.

**Drivers:** DA01, DA10.

### Consecuencias

- configuración mediante variables de entorno;
- filesystem local no persistente como dependencia de negocio;
- necesidad de health checks;
- portabilidad del contenedor.

---

# ADR-014 — Cloudflare como proveedor DNS y capa perimetral de la API

**Estado:** *Superseded* por ADR-020 (DNS en Amazon Route 53; perímetro único con Amazon CloudFront + AWS WAF para frontend y API).

**Decisión:** Cloudflare administrará el DNS del dominio de DMGOTRAVEL y actuará como capa perimetral de seguridad para la **API pública**. El frontend utilizará la infraestructura Edge/CDN nativa de Vercel.

**Drivers:** DA01, DA03, DA10.

## Frontend

La publicación del frontend seguirá este flujo:

```text
Usuario
   |
   v
dmgotravel.com / www.dmgotravel.com
   |
   v
Cloudflare DNS
DNS Only
   |
   v
Vercel
Edge / CDN / Hosting
   |
   v
React + TypeScript
```

### Decisiones para frontend

- Cloudflare administrará DNS.
- No se añadirá inicialmente un proxy Cloudflare delante de Vercel.
- Vercel proporcionará hosting y Edge/CDN del frontend.
- Esta separación evita una capa de proxy innecesaria para el sitio web.

## API

La API seguirá este flujo:

```text
React + TypeScript
        |
        v
api.dmgotravel.com
        |
        v
Cloudflare Proxy
WAF / TLS / DDoS
        |
        v
Render
        |
        v
ASP.NET Core REST API
Monolito Modular
```

### Responsabilidades de Cloudflare para la API

- DNS;
- proxy HTTP/HTTPS;
- TLS;
- WAF;
- mitigación DDoS;
- filtrado de tráfico;
- reglas perimetrales;
- rate limiting perimetral cuando sea apropiado.

### Responsabilidades que Cloudflare no asume

Cloudflare no implementará:

- lógica de negocio;
- reglas de reservas;
- autorización del dominio;
- procesamiento de pagos;
- acceso directo a PostgreSQL;
- CQRS;
- lógica de inventario.

Estas responsabilidades permanecen en ASP.NET Core.

### Consecuencias

- el frontend utiliza directamente la infraestructura Edge/CDN de Vercel;
- la API dispone de una capa perimetral independiente;
- se mantiene un único backend de negocio;
- no se introduce un API Gateway independiente;
- se reduce duplicidad de infraestructura delante del frontend.

---

# ADR-015 — Contratos API mediante OpenAPI

**Estado:** Aceptada.

**Decisión:** La API deberá documentarse mediante OpenAPI/Swagger.

**Drivers:** DA09.

### Objetivos

- contrato claro entre React + TypeScript y ASP.NET Core;
- documentación de endpoints;
- definición de DTOs;
- facilitar pruebas e integración;
- permitir generación o tipado futuro de clientes a partir del contrato.

---

# ADR-016 — ProblemDetails para errores HTTP

**Estado:** Aceptada.

**Decisión:** La API utilizará un formato consistente basado en `ProblemDetails` para errores.

**Drivers:** DA09, AC08, AC10.

Ejemplo conceptual:

```json
{
  "type": "https://dmgotravel/errors/insufficient-capacity",
  "title": "Insufficient capacity",
  "status": 409,
  "detail": "No existen cupos suficientes.",
  "traceId": "..."
}
```

---

# ADR-017 — API Gateway independiente

**Estado:** Diferida / No adoptada en la primera versión.

**Decisión:** DMGOTRAVEL no implementará un API Gateway independiente durante la primera versión.

### Justificación

El sistema utiliza un único backend Monolito Modular en ASP.NET Core. Las capacidades que normalmente justificarían un Gateway ya están cubiertas por:

- Cloudflare: WAF, DDoS, TLS, DNS y políticas perimetrales para la API;
- ASP.NET Core: routing, JWT, autorización, CORS, rate limiting, logging, OpenAPI y middleware.

Añadir YARP en esta fase duplicaría responsabilidades y aumentaría:

- complejidad operativa;
- mantenimiento;
- despliegues;
- observabilidad;
- posibles puntos de fallo.

### Evolución futura

La decisión podrá revisarse si aparecen:

- múltiples backends;
- BFF;
- microservicios;
- APIs especializadas;
- routing avanzado;
- políticas centralizadas que justificarían una capa adicional.

---

# ADR-018 — Mensajería asíncrona con RabbitMQ respaldada por Transactional Outbox

**Estado:** Aceptada (evoluciona y complementa ADR-005).

**Decisión:** Incorporar **RabbitMQ 4+** (mediante `RabbitMQ.Client` v7 nativo asíncrono sobre AMQP 0-9-1) exclusivamente dentro de `DMGoTravel.Infrastructure` como transporte de colas durables aguas abajo del *Transactional Outbox* de PostgreSQL, manteniendo un modo de respaldo `InProcess` configurable (`Messaging:Provider = "InProcess" | "RabbitMq"`).

**Drivers:** AC02, AC07, AC09, AC11, ADR-001, ADR-002, ADR-008.

### Justificación

- Sustituye la latencia de sondeo periódico por despacho casi en tiempo real (`≤ 2 s`) para notificaciones transaccionales (`dmgo.notifications.dispatch`), recuperación de auditoría post-cobro (`dmgo.audit.recovery`) y disparo concurrente de vencimientos de reservas (`dmgo.reservations.expiry`).
- Preserva **cero pérdida de mensajes** ante caídas del broker gracias a que la intención autoritativa se persiste primero en PostgreSQL (`NotificationDelivery`, `PendingAuditEntry`, `Reservation`) y un `OutboxRelayWorker` publica sobres ligeros con *publisher confirms* y `DeliveryMode = Persistent`.
- Gestiona fallos transitorios mediante colas de reintento con *backoff* basado en TTL (`dmgo.retry`) y aísla mensajes irrecuperables o malformados en *Dead-Letter Queues* (`dmgo.dlx` → `*.dlq`) sin bucles infinitos.
- Evita dependencias comerciales de terceros en `Domain` y `Application` y preserva el 100% de las pruebas existentes ejecutables offline en modo `InProcess`.

### Reglas arquitectónicas

- `DMGoTravel.Domain` y `DMGoTravel.Application` mantienen cero referencias a `RabbitMQ.Client` (verificado por `CleanArchitectureTests`).
- Ningún payload de mensaje contiene PAN, CVV, contraseñas, tokens JWT/refresh ni secretos (`RN-18`, `RS02`, `RS07`); únicamente identificadores ligeros de referencia y `CorrelationId`.
- Todos los consumidores verifican de forma idempotente el estado transaccional en PostgreSQL antes de ejecutar efectos secundarios (`RN-16`, `RN-22`).

---

# ADR-019 — Caché distribuida de lecturas públicas con Redis y degradación fail-open

**Estado:** Aceptada.

**Decisión:** Incorporar **Redis 7+** (`StackExchange.Redis`) exclusivamente en `DMGoTravel.Infrastructure` detrás de los puertos `IPublicReadCache` e `ICacheInvalidator` para servir proyecciones DTO de lectura pública descriptiva (catálogo de tours/paquetes, movilidad informativa y vitrina pública de hoteles), con invalidación multi-instancia O(1) por versión (*epoch*) post-commit y degradación transparente *fail-open* hacia PostgreSQL / `IMemoryCache` (`Caching:Provider = "Memory" | "Redis"`).

**Drivers:** AC01, AC02, AC03, RP06.

### Justificación

- Elimina la desincronización de caché en memoria (`IMemoryCache`) cuando el Monolito Modular escala horizontalmente en múltiples instancias detrás de Cloudflare/Render.
- Cachear DTOs inmutables de `Application` mantiene intactas las entidades encapsuladas de `DMGoTravel.Domain` sin atributos de serialización ni referencias circulares.
- La invalidación basada en incremento atómico de *epoch* (`INCR dmgo:v1:{scope}:epoch`) invalida todas las vistas filtradas en O(1) tras confirmar el commit en PostgreSQL, evitando comandos bloqueantes (`KEYS *`).
- La política *fail-open* (`AbortOnConnectFail = false`, timeout corto `≤ 200 ms`) garantiza `0.00%` de errores HTTP 5xx si Redis sufre una caída temporal (`AC02`).

### Reglas arquitectónicas (`RP06` no negociable)

- **Prohibición estricta:** Redis jamás almacena ni actúa como fuente de verdad de cupos de salidas (`TourDeparture`), inventario hotelero (`RoomInventoryNight`), reservas (`Reservation`), intentos de pago (`PaymentAttempt`), devoluciones (`RefundCase`), registros de idempotencia, tokens ni auditoría.
- Toda consulta o bloqueo de disponibilidad para reserva consulta directamente PostgreSQL dentro de `IUnitOfWork`.

---

# ADR-020 — Despliegue productivo en AWS (us-east-2 + Edge us-east-1) con CloudFront, EC2, RDS y S3

**Estado:** Aceptada (2026-12-10). Reemplaza total o parcialmente ADR-004, ADR-006, ADR-012, ADR-013 y ADR-014.

**Decisión:** Desplegar DMGOTRAVEL en **AWS región `us-east-2` (Ohio)** para los recursos regionales (en cumplimiento de la *Service Control Policy (SCP)* organizacional de la cuenta AWS `057122764582`; originalmente diseñado para `sa-east-1` y totalmente portable vía `var.aws_region`) y en **`us-east-1`** para CloudFront, AWS WAFv2 (`scope = CLOUDFRONT`) y el certificado ACM público de CloudFront, según el diagrama [`img/DMGOTRAVEL-despliegue-aws.jpg`](../../img/DMGOTRAVEL-despliegue-aws.jpg) y la especificación [`specs/015-aws-deployment`](../../specs/015-aws-deployment/spec.md):

```text
Usuarios -> Route 53 -> CloudFront + AWS WAF
                          |-- default (/*)            -> S3 frontend privado (OAC)
                          '-- /api/*, /health, ...    -> ALB (HTTPS) -> EC2 (Docker, ASP.NET Core 10, :8080)
                                                                      |-> RDS PostgreSQL 16 (privado, KMS)
                                                                      |-> S3 multimedia privado (IAM, S3MediaStorage)
                                                                      |-> Secrets Manager (secretos)
                                                                      '-> CloudWatch (logs / métricas / alarmas)
GitHub Actions (OIDC) -> Amazon ECR (tag = commit SHA) -> AWS Systems Manager (Run Command) -> EC2
```

**Drivers:** AC01, AC02, AC04, AC05, AC09, AC11, RS02, DA01, DA10, ADR-001, ADR-002.

### Justificación

- Consolida hosting, base de datos, almacenamiento, DNS, perímetro, secretos, observabilidad y CI/CD en un único proveedor con IAM de mínimo privilegio, reduciendo credenciales de larga duración repartidas en Vercel, Render, Supabase y Cloudflare.
- `us-east-2` (Ohio) cumple con la SCP organizacional de la cuenta AWS productiva (`057122764582`) y ofrece el catálogo completo de servicios necesarios a menor costo; la infraestructura queda parametrizada (`var.aws_region`) para portabilidad a `sa-east-1` u otra región sin cambios estructurales.
- Un **único dominio** servido por CloudFront (frontend + `/api/*`) convierte el SPA y la API en *same-origin*: elimina CORS en producción y permite cookies de autenticación `SameSite=Lax/Strict` en lugar de `SameSite=None`.
- Mantiene intacto el Monolito Modular (ADR-001) y Clean Architecture (ADR-002): el cambio es exclusivamente de infraestructura y de adaptadores (`IMediaStorage` → `S3MediaStorage`).
- RDS en subredes privadas, S3 con *Block Public Access* + OAC, ALB que solo acepta tráfico de CloudFront y EC2 sin SSH público (acceso por SSM) cumplen defensa en profundidad (`AC04`, `RS01`–`RS12`).

### Reglas arquitectónicas

- EC2 ejecuta **un único contenedor** del monolito modular; los `BackgroundService` siguen en el mismo proceso.
- Redis y RabbitMQ (ADR-018, ADR-019) quedan como **componentes evolutivos**: en v1 AWS se usa `Caching:Provider=Memory` y `Messaging:Provider=InProcess`. Su activación futura en AWS (Amazon ElastiCache / Amazon MQ for RabbitMQ) requerirá actualizar esta ADR, sin cambios de código de negocio.
- Ningún secreto real en Git, imagen Docker ni variables de GitHub: los secretos de ejecución viven en **AWS Secrets Manager**; GitHub Actions se autentica con **OIDC** (sin access keys).
- Las imágenes Docker se versionan por **commit SHA** (inmutables) y el *rollback* consiste en redesplegar un SHA anterior.
- La infraestructura se define como código (Terraform en `infra/terraform/`) y no se crean recursos productivos manualmente salvo el *bootstrap* documentado.
- Culqi, Resend y Google OAuth se conservan (ADR-007, ADR-008, ADR-009); solo cambian sus URLs de webhook/redirect al dominio servido por CloudFront.

### Consecuencias

- Se implementa un adaptador `S3MediaStorage` (AWS SDK for .NET, solo en `DMGoTravel.Infrastructure`) seleccionable por configuración (`Media:Provider = Local | S3`).
- Se añade un workflow `.github/workflows/deploy-aws.yml` y un script de despliegue en EC2 invocado por SSM.
- Coste fijo mensual mayor que el plan gratuito de Render/Vercel/Supabase (ALB, NAT Gateway, RDS, WAF); se documenta en `specs/015-aws-deployment/research.md`.
- v1 es una sola instancia EC2 (sin alta disponibilidad de cómputo); el ALB y la red de 2 AZ dejan preparada la evolución a Auto Scaling Group.

---

# Matriz resumida

| ADR | Decisión | Estado |
|---|---|---|
| ADR-001 | Monolito Modular ASP.NET Core | Aceptada |
| ADR-002 | Clean Architecture | Aceptada |
| ADR-003 | CQRS + MediatR | Aceptada |
| ADR-004 | PostgreSQL + Supabase | Parcialmente Superseded por ADR-020 (RDS) |
| ADR-005 | Tareas en segundo plano (evolucionada por ADR-018) | Evolucionada por ADR-018 |
| ADR-006 | Cloudflare R2 | Superseded por ADR-020 (S3) |
| ADR-007 | Culqi | Aceptada |
| ADR-008 | Resend | Aceptada |
| ADR-009 | Identity + JWT + Google OAuth 2.0 / OIDC | Aceptada |
| ADR-010 | Soft delete | Aceptada |
| ADR-011 | Snapshot de precios | Aceptada |
| ADR-012 | React + TypeScript + Vite + Vercel | Parcialmente Superseded por ADR-020 (S3 + CloudFront) |
| ADR-013 | Docker + Render | Parcialmente Superseded por ADR-020 (EC2 + ALB) |
| ADR-014 | Cloudflare DNS + Proxy/WAF para API | Superseded por ADR-020 (Route 53 + CloudFront + WAF) |
| ADR-015 | OpenAPI | Aceptada |
| ADR-016 | ProblemDetails | Aceptada |
| ADR-017 | API Gateway independiente | Diferida / No adoptada |
| ADR-018 | RabbitMQ + Transactional Outbox (con fallback InProcess) | Aceptada |
| ADR-019 | Redis Caché Distribuida Pública (RP06 + fail-open) | Aceptada |
| ADR-020 | Despliegue AWS us-east-2 + Edge us-east-1 (CloudFront + WAF, S3, ALB, EC2, RDS, Secrets Manager, CloudWatch, ECR, SSM, GitHub OIDC) | Aceptada |

---

# Stack oficial resultante

```text
Frontend
  React
  TypeScript
  Vite
  Amazon S3 (privado, OAC) + Amazon CloudFront

Backend
  ASP.NET Core
  C#
  Clean Architecture
  Modular Monolith
  CQRS
  MediatR
  FluentValidation

Messaging & Caching (evolutivos; v1 AWS = InProcess / Memory)
  RabbitMQ 4+ (RabbitMQ.Client + Outbox / DLQ + fallback InProcess)
  Redis 7+ (StackExchange.Redis + invalidación epoch + fail-open)

Security
  PBKDF2 + RS256 JWT + Refresh Tokens rotativos
  Google OAuth 2.0 / OpenID Connect (PKCE S256)
  RBAC

Persistence
  PostgreSQL 16
  Amazon RDS (subredes privadas, cifrado KMS)
  Entity Framework Core
  Npgsql

Integrations
  Culqi
  Resend
  Amazon S3 (multimedia privada vía IAM)

Infrastructure (AWS us-east-2 + Edge us-east-1, ADR-020)
  Docker
  Amazon EC2 + Application Load Balancer
  Amazon Route 53
  Amazon CloudFront + AWS WAF
  AWS Secrets Manager + AWS KMS
  Amazon CloudWatch
  Amazon ECR + AWS Systems Manager
  GitHub Actions (OIDC) + Terraform
```

---

# Regla de gobierno documental

Si una decisión futura contradice una ADR aceptada, se deberá:

1. crear una nueva ADR;
2. marcar la anterior como `Superseded`;
3. actualizar requisitos y restricciones afectados;
4. actualizar README y diagramas;
5. actualizar las especificaciones de Spec Kit afectadas;
6. evitar mantener dos decisiones incompatibles como activas.
