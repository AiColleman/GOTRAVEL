# 09. Estilo arquitectónico

## Propósito

DMGOTRAVEL combina estilos y patrones para resolver la distribución física de la solución y la organización interna del backend.

La arquitectura utiliza:

1. **Cliente-Servidor**.
2. **Monolito Modular**.
3. **Clean Architecture**.
4. **CQRS**.

La primera versión mantiene un único backend de negocio y no utiliza microservicios ni un API Gateway independiente.

---

# 1. Cliente-Servidor

DMGOTRAVEL separa la interfaz web del backend.

```text
React + TypeScript
Vite (S3 privado + CloudFront)
   |
HTTPS / REST / JSON (same-origin)
   |
Amazon CloudFront + AWS WAF -> Application Load Balancer
   |
ASP.NET Core REST API (EC2 Docker)
```

## Cliente

Responsabilidades:

- interfaz;
- navegación;
- formularios;
- estado visual;
- validaciones de experiencia de usuario;
- consumo de la API REST;
- presentación de estados de reservas y pagos.

Tecnología:

```text
React
TypeScript
Vite
Amazon S3 (privado, OAC) + Amazon CloudFront
```

### Despliegue del cliente

```text
Usuario
   |
   v
Amazon Route 53
   |
   v
Amazon CloudFront + AWS WAF
   |
   v
S3 Frontend (privado, OAC)
   |
   v
React + TypeScript
```

Route 53 administra el DNS y CloudFront + WAF entrega el frontend estático desde un bucket S3 privado mediante OAC (`ADR-020`).

---

## Servidor

Responsabilidades:

- autenticación;
- autorización;
- reglas de negocio;
- catálogo;
- hoteles;
- reservas;
- disponibilidad;
- pagos;
- notificaciones;
- auditoría;
- reportes;
- persistencia;
- integraciones externas;
- trabajos en segundo plano.

Tecnología:

```text
ASP.NET Core
C#
Amazon EC2 + Application Load Balancer
Docker
```

### Acceso a la API

```text
React + TypeScript
        |
        v
https://dmgotravel.com/api/*  (same-origin)
        |
        v
Amazon CloudFront + AWS WAF
        |
        v
Application Load Balancer (HTTPS)
        |
        v
Amazon EC2 (Docker) -> ASP.NET Core REST API
```

CloudFront + AWS WAF y el ALB protegen el perímetro de la API, pero no contienen lógica de negocio (`ADR-020`).

---

# 2. Monolito Modular

El backend se implementa como **una única aplicación desplegable**.

```text
DMGOTRAVEL MONOLITH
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

Los módulos son separaciones lógicas, no servicios independientes.

Por tanto:

```text
Identity        != microservicio
Catalog         != microservicio
Hotels          != microservicio
Reservations    != microservicio
Payments        != microservicio
Notifications   != microservicio
```

Todos los módulos:

- pertenecen al mismo backend;
- se despliegan juntos;
- ejecutan dentro de la misma aplicación;
- utilizan PostgreSQL como persistencia principal;
- respetan límites funcionales internos.

---

# 3. Clean Architecture

La organización técnica del backend utiliza:

```text
Presentation
Application
Domain
Infrastructure
```

| Capa | Responsabilidad |
|---|---|
| **Domain** | Entidades, Value Objects, invariantes y reglas del negocio. |
| **Application** | Casos de uso, Commands, Queries, DTOs, validaciones y contratos. |
| **Infrastructure** | EF Core, PostgreSQL, Identity, Culqi, Resend, Amazon S3 (`S3MediaStorage`) y `BackgroundService` Outbox. |
| **Presentation** | API REST, endpoints, autenticación, autorización, middleware y HTTP. |

### Dependencias permitidas

```text
Presentation -> Application
Application  -> Domain
Infrastructure -> Application
Infrastructure -> Domain
```

### Dependencias no permitidas

```text
Domain -> Infrastructure
Domain -> Presentation
Application -> Presentation
```

Las reglas del dominio no dependen de proveedores externos ni detalles de hosting.

---

# 4. CQRS

Dentro de Application se separarán las operaciones de escritura y lectura.

## Commands

Ejemplos:

```text
CreateReservationCommand
CancelReservationCommand
ConfirmPaymentCommand
CreateHotelCommand
UpdateOfferCommand
```

## Queries

Ejemplos:

```text
GetCatalogQuery
GetOfferByIdQuery
GetHotelsQuery
GetMyReservationsQuery
GetAdminReservationsQuery
```

CQRS se utilizará para organizar los casos de uso del Monolito Modular.

CQRS no implica:

- microservicios;
- múltiples bases de datos;
- mensajería distribuida;
- event sourcing;
- buses externos.

---

# 5. API REST

La API REST forma parte de la capa **Presentation** del monolito.

```text
DMGOTRAVEL
|
+-- Presentation
|   +-- REST API
|
+-- Application
+-- Domain
+-- Infrastructure
```

La API REST **no es otro sistema ni otro servicio de negocio separado**.

Rutas conceptuales:

```text
/api/v1/auth
/api/v1/catalog
/api/v1/hotels
/api/v1/reservations
/api/v1/payments
/api/v1/admin
/api/v1/webhooks
```

La API utilizará:

- HTTPS;
- JSON;
- JWT;
- RBAC;
- CORS restrictivo;
- rate limiting;
- OpenAPI;
- ProblemDetails;
- logging estructurado;
- CorrelationId.

---

# 6. Capa perimetral

Amazon CloudFront + AWS WAF + Application Load Balancer se utilizan delante del frontend y la API para responsabilidades de infraestructura (`ADR-020`).

```text
Internet
   |
Amazon CloudFront + AWS WAF
   |
Application Load Balancer (HTTPS)
   |
Amazon EC2 (Docker) -> ASP.NET Core REST API
```

El perímetro AWS proporciona:

- DNS (Amazon Route 53);
- CDN y terminación TLS (CloudFront);
- WAF gestionado, mitigación DDoS y *rate limiting* por IP (AWS WAF);
- balanceo y *health checks* (ALB).

CloudFront, WAF y el ALB **no implementan**:

- autenticación de dominio;
- reglas de reserva;
- lógica de pagos;
- CQRS;
- acceso a PostgreSQL;
- lógica de inventario.

Estas responsabilidades permanecen en ASP.NET Core.

---

# 7. Relación entre componentes

```mermaid
flowchart LR

    USER["👤 Usuario"]
    R53["Amazon Route 53<br/>DNS"]
    CF["Amazon CloudFront + AWS WAF<br/>CDN · WAF · TLS"]

    subgraph FRONT["Frontend (S3 privado + OAC)"]
        REACT["S3 Frontend<br/>React 19 + TypeScript + Vite"]
    end

    subgraph MONO["DMGOTRAVEL Monolith (ALB -> EC2 Docker)"]
        API["ASP.NET Core REST API"]

        Presentation["Presentation"]
        Application["Application"]
        Domain["Domain"]
        Infrastructure["Infrastructure"]

        API --> Presentation
        Presentation --> Application
        Application --> Domain
        Infrastructure --> Application
        Infrastructure --> Domain
    end

    DB[("Amazon RDS<br/>PostgreSQL 16 privado")]
    S3M["Amazon S3 (Multimedia privado)"]
    CULQI["Culqi"]
    RESEND["Resend"]
    GOOGLE["Google OAuth 2.0 / OIDC"]

    USER --> R53
    USER --> CF
    CF -->|"default /*"| REACT
    CF -->|"/api/* · /health"| API

    Infrastructure --> DB
    Infrastructure --> S3M
    Infrastructure --> CULQI
    Infrastructure --> RESEND
    Infrastructure --> GOOGLE
```

---

![Diagrama de Estilo Arquitectónico](/img/DMGOTRAVEL-estilo-arquitectonico.png)

# 8. Despliegue

La arquitectura productiva en AWS `us-east-2` (`ADR-020`) utiliza:

```text
Frontend
  React + TypeScript
  Vite
  Amazon S3 (privado, OAC) + Amazon CloudFront

Perímetro único
  Amazon Route 53
  Amazon CloudFront + AWS WAF

Backend
  ASP.NET Core
  Monolito Modular
  Docker
  Amazon EC2 + Application Load Balancer

Persistencia
  PostgreSQL 16
  Amazon RDS (subredes privadas, KMS)

Archivos
  Amazon S3 (privado, IAM)

Integraciones
  Culqi
  Resend
  Google OAuth 2.0 / OpenID Connect
```

No se implementa un API Gateway independiente en V1.

---

# 9. Evolución

La evolución prevista prioriza optimizar el monolito antes de introducir arquitectura distribuida.

```text
Monolito Modular
      |
      v
Optimización del monolito
      |
      v
Escalado vertical
      |
      v
Escalado horizontal
      |
      v
Caché distribuida si existe necesidad
      |
      v
Workers separados si existe necesidad
      |
      v
API Gateway si existe justificación
      |
      v
Extracción selectiva de servicios
```

La adopción de microservicios no se considera un objetivo por sí mismo.

Cualquier cambio que introduzca:

- microservicios;
- API Gateway;
- Redis;
- RabbitMQ;
- Kafka;
- Kubernetes;

deberá justificarse mediante una nueva ADR.
