# 08. Arquitectura inicial

## Propósito

Este documento define la arquitectura inicial de **DMGOTRAVEL** a partir de las decisiones adoptadas en el análisis del sistema.

La solución se implementará como una aplicación web con:

- **Frontend:** React + TypeScript.
- **Build tool frontend:** Vite.
- **Backend:** ASP.NET Core.
- **Estilo de backend:** Monolito Modular.
- **Enfoque interno:** Clean Architecture.
- **Patrón de aplicación:** CQRS con MediatR.
- **Persistencia:** PostgreSQL 16 (Amazon RDS privado, cifrado KMS) mediante Entity Framework Core.
- **Background Jobs:** `BackgroundService` + Transactional Outbox sobre PostgreSQL (`ADR-018`; RabbitMQ evolutivo).
- **Pagos:** Culqi.
- **Correo:** Resend.
- **Multimedia:** Amazon S3 (bucket privado vía IAM, `S3MediaStorage`).
- **Hosting frontend:** Amazon S3 (privado, OAC) + Amazon CloudFront.
- **Hosting backend:** Amazon EC2 (Docker) detrás de Application Load Balancer (`us-east-2`).
- **DNS y perímetro:** Amazon Route 53 + Amazon CloudFront + AWS WAF (`ADR-020`).
- **API Gateway independiente:** no requerido en la primera versión.

---

# 1. Vista general

DMGOTRAVEL se organiza en cuatro zonas principales:

```text
1. Frontend
2. Capa perimetral de la API
3. Backend monolítico
4. Persistencia e integraciones externas
```

```mermaid
flowchart LR

    U["👤 Cliente / Administrador"]
    R53["Amazon Route 53<br/>DNS"]
    CF["Amazon CloudFront + AWS WAF<br/>CDN · HTTPS · WAF"]

    subgraph FRONT["Frontend (S3 privado + OAC)"]
        S3F[("S3 Frontend<br/>React 19 + TypeScript + Vite")]
    end

    subgraph BACK["Backend (VPC 10.20.0.0/16 · us-east-2)"]
        ALB["Application Load Balancer<br/>HTTPS · health checks"]
        EC2["Amazon EC2 (Docker)<br/>ASP.NET Core 10 · Monolito Modular :8080"]

        ALB --> EC2
    end

    subgraph DATA["Persistencia y soporte AWS"]
        DB[("Amazon RDS<br/>PostgreSQL 16 · privado · KMS")]
        S3M[("Amazon S3<br/>Multimedia privado · IAM")]
        SM["Secrets Manager & CloudWatch"]
    end

    subgraph EXT["Servicios externos"]
        CULQI["Culqi"]
        RESEND["Resend"]
        GOOGLE["Google OAuth 2.0<br/>OpenID Connect"]
    end

    U --> R53
    U -->|"HTTPS (same-origin)"| CF
    CF -->|"default /*"| S3F
    CF -->|"/api/* · /health"| ALB

    EC2 --> DB
    EC2 --> S3M
    EC2 --> SM
    EC2 <--> CULQI
    EC2 --> RESEND
    EC2 <--> GOOGLE
```

---

![Diagrama de la arquitectura inicial](/img/DMGOTRAVEL-arquitectura-inicial.png)
# 2. Flujo de acceso

## 2.1 Frontend y API (same-origin en AWS `us-east-2`)

Frontend y API se publican bajo el mismo dominio servido por **Amazon CloudFront + AWS WAF** (`ADR-020`):

```text
https://dmgotravel.com          -> S3 Frontend privado (OAC) -> React + TypeScript
https://dmgotravel.com/api/*    -> Application Load Balancer (HTTPS) -> EC2 Docker (ASP.NET Core 10)
https://dmgotravel.com/health   -> Application Load Balancer (HTTPS) -> EC2 Docker (ASP.NET Core 10)
```

En esta primera versión **no existe un API Gateway independiente**. Ver detalle en [`arquitectura-de-despliegue.md`](./arquitectura-de-despliegue.md).

---

# 3. Backend monolítico

El backend constituye una sola aplicación desplegable.

```text
DMGOTRAVEL Backend
|
+-- Identity
+-- Catalog
+-- Hotels
+-- Reservations
+-- Payments
+-- Notifications
+-- Reports
+-- Audit
+-- Background Jobs
```

Todos los módulos forman parte de la misma solución, se despliegan juntos y utilizan la misma persistencia PostgreSQL.

Esto corresponde a un **Monolito Modular**, no a microservicios.

---

# 4. Módulos funcionales

| Módulo | Responsabilidad |
|---|---|
| **Identity** | Usuarios, autenticación, roles y Google OAuth/OIDC. |
| **Catalog** | Tours, servicios, paquetes e imágenes. |
| **Hotels** | Hoteles, tipos de habitación, tarifas e inventario. |
| **Reservations** | Reservas, disponibilidad y ciclo de vida. |
| **Payments** | Culqi, pagos, eventos e idempotencia. |
| **Notifications** | Correos transaccionales mediante Resend. |
| **Reports** | Indicadores y reportes. |
| **Audit** | Registro de operaciones críticas. |
| **Background Jobs** | Vencimiento de reservas y outbox con `BackgroundService` sobre PostgreSQL (`ADR-018`). |

---

# 5. Clean Architecture

```text
Presentation
Application
Domain
Infrastructure
```

```mermaid
flowchart TB
    Presentation["Presentation<br/>ASP.NET Core REST API"]
    Application["Application<br/>CQRS / MediatR / Use Cases"]
    Domain["Domain<br/>Entidades / Reglas / Value Objects"]
    Infrastructure["Infrastructure<br/>EF Core / Culqi / Resend / S3 / Identity"]

    Presentation --> Application
    Application --> Domain
    Infrastructure --> Application
    Infrastructure --> Domain
```

---

# 6. Persistencia

```text
PostgreSQL 16
Amazon RDS (subredes privadas, cifrado KMS)
Entity Framework Core
Npgsql
```

El backend será el único responsable de acceder a la base de datos.

```text
React + TypeScript
        |
        v
REST API
        |
        v
ASP.NET Core
        |
        v
EF Core
        |
        v
PostgreSQL
```

---

# 7. Servicios externos

## Culqi

Los Webhooks serán recibidos por la propia API.

```text
POST /api/v1/webhooks/culqi
```

## Resend

```text
ASP.NET Core
  |
  v
Resend API
```

## Amazon S3 (Multimedia)

```text
ASP.NET Core (S3MediaStorage vía IAM)
  |
  v
Amazon S3 (bucket privado)
```

## Google

```text
Usuario
  |
Google OAuth 2.0 / OpenID Connect
  |
ASP.NET Core
  |
JWT propio de DMGOTRAVEL
```

---

# 8. Background Jobs

Hangfire formará parte del mismo backend monolítico.

```text
DMGOTRAVEL Monolith
|
+-- API REST
+-- CQRS
+-- EF Core
+-- Hangfire
```

Hangfire no constituye un microservicio separado.

---

# 9. Evolución futura

La primera versión no requiere:

- microservicios;
- service mesh;
- API Gateway independiente;
- event bus distribuido;
- múltiples bases de datos por módulo.

Un API Gateway podrá evaluarse si aparecen múltiples APIs, BFF, microservicios o necesidades avanzadas de routing.
