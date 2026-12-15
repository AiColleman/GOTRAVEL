<div align="center">

# 🌎 DMGOTRAVEL

### Sistema Web para Agencia y Operadora Turística

**Plataforma integral para la gestión de servicios turísticos, hoteles, reservas, pagos, clientes y operación administrativa.**

<br>

![React](https://img.shields.io/badge/React-Frontend-61DAFB?logo=react&logoColor=white)
![TypeScript](https://img.shields.io/badge/TypeScript-Language-3178C6?logo=typescript&logoColor=white)
![Vite](https://img.shields.io/badge/Vite-Build-646CFF?logo=vite&logoColor=white)
![ASP.NET Core](https://img.shields.io/badge/ASP.NET_Core-Backend-512BD4?logo=dotnet&logoColor=white)
![PostgreSQL](https://img.shields.io/badge/PostgreSQL-Database-4169E1?logo=postgresql&logoColor=white)
![Docker](https://img.shields.io/badge/Docker-Container-2496ED?logo=docker&logoColor=white)
![AWS](https://img.shields.io/badge/AWS-sa--east--1-FF9900?logo=amazonaws&logoColor=white)
![CloudFront](https://img.shields.io/badge/CloudFront+WAF-Edge-8C4FFF?logo=amazonaws&logoColor=white)
![Amazon RDS](https://img.shields.io/badge/Amazon_RDS-PostgreSQL_16-527FFF?logo=amazonrds&logoColor=white)

<br>

**Cliente-Servidor · Monolito Modular · Clean Architecture · CQRS · REST API**

<br>

**Autor: Camilo Conde**

</div>

---

## 📑 Contenido

- [Descripción](#-descripción)
- [Estado del proyecto](#-estado-del-proyecto)
- [Objetivos](#-objetivos)
- [Actores](#-actores)
- [Funcionalidades](#-funcionalidades)
- [Arquitectura](#️-arquitectura)
- [Monolito Modular](#-monolito-modular)
- [Clean Architecture](#-clean-architecture)
- [Stack tecnológico](#️-stack-tecnológico)
- [Flujo de reserva](#-flujo-de-reserva)
- [Flujo de pago](#-flujo-de-pago)
- [Seguridad](#-seguridad)
- [Persistencia y concurrencia](#-persistencia-y-concurrencia)
- [Infraestructura y despliegue](#️-infraestructura-y-despliegue)
- [Metodología de implementación](#-metodología-de-implementación)
- [Estructura del repositorio](#️-estructura-del-repositorio)
- [Documentación](#-documentación)
- [Decisiones arquitectónicas](#-decisiones-arquitectónicas)
- [Roadmap](#️-roadmap)
- [Convenciones](#-convenciones)
- [Autor](#-autor)

---

# 📌 Descripción

**DMGOTRAVEL** es un sistema web para una **agencia y operadora turística**, orientado a centralizar la publicación y comercialización de servicios turísticos y alojamiento.

La plataforma permitirá administrar:

- tours y servicios turísticos;
- paquetes;
- hoteles;
- tipos de habitación;
- disponibilidad e inventario;
- reservas simples y compuestas;
- pagos electrónicos;
- clientes;
- notificaciones;
- auditoría;
- reportes administrativos.

El cliente podrá explorar el catálogo, autenticarse, crear una reserva, agregar alojamiento de forma opcional, realizar el pago y consultar su historial.

El administrador podrá gestionar catálogo, hoteles, disponibilidad, reservas, clientes, auditoría e indicadores operativos.

> El backend se diseña como un **Monolito Modular en ASP.NET Core**, utilizando **Clean Architecture**, **CQRS con MediatR**, **Entity Framework Core** y **PostgreSQL**.

---

# 📊 Estado del proyecto

> **Fase actual: Specs `001`–`014` implementadas; Spec `015-aws-deployment` documentada y lista para implementación.** Monolito Modular en ASP.NET Core 10 con OpenAPI/Swagger, caché (`Memory` / `Redis` evolutivo), mensajería (`InProcess` / `RabbitMQ` evolutivo), integración HTTP con **Culqi** (tarjeta/Yape + devoluciones + webhooks HMAC), **Resend** (outbox + webhooks Svix), **Google OAuth 2.0 PKCE**, CI/CD y suites xUnit / Vitest / Playwright. Pendiente principal para salida a producción: aprovisionamiento e implementación en **AWS `us-east-2` (Ohio)** + **`us-east-1`** para CloudFront/WAF/ACM según [`ADR-020`](docs/01-analisis-de-sistema/07-desiciones-arquitectonicas.md) y [`specs/015-aws-deployment/`](specs/015-aws-deployment/spec.md).

| Área | Estado |
|---|:---:|
| Actores | ✅ |
| Historias de usuario | ✅ |
| Requisitos funcionales | ✅ |
| Reglas de negocio | ✅ |
| Atributos de calidad | ✅ |
| Restricciones | ✅ |
| Drivers arquitectónicos | ✅ |
| Decisiones arquitectónicas (ADR) | ✅ |
| Arquitectura inicial | ✅ |
| Estilo arquitectónico | ✅ |
| Clean Architecture | ✅ |
| Arquitectura de despliegue | ✅ |
| Modelo de dominio detallado | ✅ |
| Modelo de datos / ERD y migraciones EF Core | ✅ |
| Contrato OpenAPI 3.1 + Swagger UI (`/swagger`) | ✅ |
| Especificaciones SDD / Spec Kit (`.specify/memory/constitution.md` v1.2.0, `specs/001`–`015` y archivo histórico `sdd/`) | ✅ |
| Backend ASP.NET Core 10 + PostgreSQL 16 + Caché Decorator | ✅ |
| Pruebas automatizadas (xUnit 120 casos: 38 Dominio, 3 Arquitectura, 79 Integración + Vitest + Playwright E2E) | ✅ |
| CI/CD (GitHub Actions `.github/workflows/ci.yml`) | ✅ |
| Evidencias de validación Sprint 2 (`docs/05-validacion-sprint2/`) | ✅ |
| Integraciones HTTP (Culqi pagos/devoluciones, Resend, Google OAuth PKCE) | ✅ |
| Frontend React 19 + TypeScript + Vite (`frontend-peru-premium/`) | ✅ |
| Producción AWS `us-east-2` + Edge `us-east-1` (CloudFront + WAF, S3, ALB, EC2, RDS, ECR, SSM) | ⏳ (`specs/015-aws-deployment`) |

---

# 🎯 Objetivos

DMGOTRAVEL busca:

- centralizar la oferta turística y hotelera;
- permitir reservas de servicios turísticos;
- permitir reservas compuestas de **tour + hotel**;
- controlar disponibilidad de tours y habitaciones;
- evitar sobreventa mediante transacciones y control de concurrencia;
- calcular los importes oficiales exclusivamente en el backend;
- procesar pagos mediante **Culqi**;
- enviar comprobantes mediante **Resend**;
- permitir autenticación local y acceso con Google;
- automatizar el vencimiento de reservas pendientes;
- conservar trazabilidad mediante auditoría;
- gestionar multimedia mediante almacenamiento de objetos;
- mantener una arquitectura simple de operar y preparada para crecer;
- evitar complejidad distribuida innecesaria durante la primera versión.

---

# 👥 Actores

| Actor | Tipo | Responsabilidad |
|---|---|---|
| 👤 **Cliente** | Humano | Consulta catálogo, se autentica, reserva, paga y gestiona su cuenta. |
| 🧑‍💼 **Administrador** | Humano | Gestiona catálogo, hoteles, reservas, clientes, auditoría y reportes. |
| 💳 **Culqi** | Sistema externo | Procesa pagos y emite eventos mediante Webhooks. |
| 🔐 **Google** | Sistema externo | Proporciona autenticación mediante OAuth 2.0 / OpenID Connect. |
| ✉️ **Resend** | Sistema externo | Envía correos transaccionales y comprobantes. |
| ☁️ **Amazon S3 (Multimedia)** | Servicio AWS (privado, IAM) | Almacena imágenes y archivos multimedia mediante `S3MediaStorage`. |
| ⚙️ **Background Workers** | Proceso interno | Ejecuta trabajos persistentes y programados dentro del monolito (`IHostedService` + PostgreSQL Outbox). |

📄 [Ver actores del sistema](./docs/01-analisis-de-sistema/01-actores_del_sistema.md)

---

# ✨ Funcionalidades

## 👤 Cliente

El cliente podrá:

- explorar ofertas turísticas activas;
- consultar el detalle de tours y paquetes;
- explorar hoteles;
- consultar tipos de habitación, tarifas y disponibilidad;
- registrarse mediante correo y contraseña;
- iniciar sesión;
- autenticarse con Google;
- crear reservas;
- agregar alojamiento opcional;
- consultar el total calculado por el backend;
- pagar mediante Culqi;
- recibir confirmaciones y comprobantes;
- consultar su historial;
- cancelar reservas en estado `pending`;
- actualizar sus datos personales;
- solicitar la eliminación lógica de su cuenta.

## 🧑‍💼 Administrador

El administrador podrá:

- crear y editar ofertas;
- activar o desactivar contenido;
- gestionar hoteles;
- gestionar tipos de habitación;
- administrar tarifas e inventario;
- consultar todas las reservas;
- gestionar transiciones de estado permitidas;
- consultar clientes;
- consultar auditoría;
- consultar indicadores;
- exportar reportes administrativos.

## ⚙️ Automatización

Los workers en segundo plano (`BackgroundService` + PostgreSQL Outbox) permiten:

- detectar reservas `pending` vencidas;
- cancelarlas automáticamente;
- liberar cupos turísticos;
- liberar inventario hotelero;
- ejecutar reintentos controlados;
- registrar acciones automáticas en auditoría.

---

# 🏗️ Arquitectura

DMGOTRAVEL utiliza una arquitectura **Cliente-Servidor** con un backend **Monolito Modular**.

El frontend y el backend se despliegan por separado, pero todas las capacidades de negocio del servidor pertenecen a **una única aplicación backend**.

```mermaid
flowchart LR

    USER["👤 Cliente / Administrador"]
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

    USER --> R53
    USER -->|"HTTPS (same-origin)"| CF
    CF -->|"default /*"| S3F
    CF -->|"/api/* · /health"| ALB

    EC2 --> DB
    EC2 --> S3M
    EC2 --> SM
    EC2 <--> CULQI
    EC2 --> RESEND
    EC2 <--> GOOGLE
```

### Principios

- frontend desacoplado servido en el mismo origen vía CloudFront;
- API REST sobre HTTPS/JSON;
- un único backend de negocio;
- Monolito Modular;
- Clean Architecture;
- CQRS;
- PostgreSQL (Amazon RDS) como fuente de verdad;
- integraciones externas mediante adaptadores;
- Amazon CloudFront + AWS WAF como capa perimetral única;
- sin API Gateway independiente en V1.

📄 [Arquitectura inicial](./docs/02-arquitectura/arquitectura-inicial.md)

---

# 📦 Monolito Modular

El backend se desplegará como **una sola aplicación**.

```text
DMGOTRAVEL
│
├── Identity
├── Catalog
├── Hotels
├── Reservations
├── Payments
├── Notifications
├── Reports
├── Audit
└── Background Jobs
```

Los módulos representan límites funcionales internos.

> **No son microservicios.**

Todos forman parte del mismo backend, comparten el mismo proceso de despliegue y utilizan PostgreSQL como persistencia principal.

| Módulo | Responsabilidad |
|---|---|
| **Identity** | Usuarios, autenticación, roles y acceso con Google. |
| **Catalog** | Tours, servicios, paquetes e imágenes. |
| **Hotels** | Hoteles, tipos de habitación, tarifas e inventario. |
| **Reservations** | Reservas, disponibilidad y ciclo de vida. |
| **Payments** | Pagos Culqi, eventos e idempotencia. |
| **Notifications** | Correos transaccionales. |
| **Reports** | Indicadores y reportes administrativos. |
| **Audit** | Registro de operaciones críticas. |
| **Background Jobs** | Vencimientos, outbox de notificaciones y recuperación mediante `BackgroundService` sobre PostgreSQL. |

---

# 🧩 Clean Architecture

El monolito se organiza internamente mediante:

```text
Presentation
Application
Domain
Infrastructure
```

```mermaid
flowchart TB

    P["Presentation<br/>REST API / JWT / Middleware"]
    A["Application<br/>CQRS / MediatR / Use Cases"]
    D["Domain<br/>Entities / Value Objects / Business Rules"]
    I["Infrastructure<br/>EF Core / Identity / Culqi / Resend / S3 / Workers"]

    P --> A
    A --> D

    I --> A
    I --> D
```

## Responsabilidades

| Capa | Responsabilidad |
|---|---|
| **Domain** | Entidades, Value Objects, invariantes y reglas de negocio. |
| **Application** | Commands, Queries, handlers, DTOs, validaciones e interfaces. |
| **Infrastructure** | EF Core, PostgreSQL, autenticación JWT/OAuth, Culqi, Resend, Amazon S3 (`S3MediaStorage`), caché y workers (`BackgroundService`). |
| **Presentation** | API REST, autenticación, autorización, middleware, OpenAPI y ProblemDetails. |

### Regla de dependencia

```text
Presentation ---> Application ---> Domain

Infrastructure ---> Application
Infrastructure ---> Domain
```

`Domain` no debe depender de ASP.NET Core, Entity Framework Core, PostgreSQL, Culqi, Resend ni SDKs de AWS.

📄 [Enfoque arquitectónico](./docs/02-arquitectura/enfoque-arquitectonico.md)

---

# 🛠️ Stack tecnológico

## Frontend

| Tecnología | Uso |
|---|---|
| **React** | Biblioteca principal de interfaz. |
| **TypeScript** | Lenguaje principal del frontend. |
| **Vite** | Desarrollo, build y empaquetado. |
| **Amazon S3 + CloudFront** | Hosting privado (OAC) y CDN del frontend (`ADR-020`). |

## Backend

| Tecnología | Uso |
|---|---|
| **ASP.NET Core** | Backend y API REST. |
| **C#** | Lenguaje principal del servidor. |
| **MediatR** | CQRS y ejecución de casos de uso. |
| **FluentValidation** | Validación de entrada. |
| **BackgroundService (`IHostedService`)** | Workers en segundo plano + Transactional Outbox sobre PostgreSQL (evolución ligera frente a Hangfire en v1). |
| **Módulo Identity + JWT RS256** | Gestión de identidad propia, hashing seguro, rotación de refresh tokens y Google OAuth 2.0 PKCE. |
| **OpenAPI / Swagger** | Contrato y documentación de API. |
| **ProblemDetails** | Formato estándar para errores HTTP. |

## Persistencia

| Tecnología | Uso |
|---|---|
| **PostgreSQL** | Base de datos relacional. |
| **Amazon RDS** | PostgreSQL 16 gestionado en subredes privadas, cifrado con KMS (`ADR-020`). |
| **Entity Framework Core** | ORM. |
| **Npgsql** | Proveedor PostgreSQL para .NET. |

## Infraestructura

| Tecnología | Uso |
|---|---|
| **Docker** | Contenedor del backend. |
| **Amazon EC2 + ALB** | Hosting del contenedor del monolito (`us-east-2`, sin SSH público). |
| **Amazon Route 53** | Administración DNS del dominio. |
| **Amazon CloudFront + AWS WAF** | CDN, TLS y protección perimetral única para frontend y API. |
| **Amazon S3 (privado)** | Almacenamiento de frontend (OAC) y multimedia (IAM). |
| **Secrets Manager & CloudWatch** | Secretos de ejecución, logs centralizados y alarmas. |
| **GitHub Actions (OIDC) + ECR + SSM** | CI/CD sin claves estáticas, imágenes versionadas por SHA y despliegue remoto. |

## Integraciones externas

| Servicio | Uso |
|---|---|
| **Culqi** | Pagos electrónicos. |
| **Resend** | Correos transaccionales. |
| **Google OAuth 2.0 / OIDC** | Autenticación social. |

---

# 🔄 Flujo de reserva

Una reserva puede contener:

```text
Tour
```

o:

```text
Tour + Hotel
```

El alojamiento es opcional.

```mermaid
sequenceDiagram

    actor Cliente
    participant Front as React + TypeScript
    participant API as ASP.NET Core API
    participant DB as PostgreSQL

    Cliente->>Front: Seleccionar tour
    Cliente->>Front: Indicar cantidad de personas

    opt Alojamiento opcional
        Cliente->>Front: Seleccionar hotel
        Cliente->>Front: Seleccionar tipo de habitación y fechas
    end

    Front->>API: Crear reserva
    API->>DB: Validar salida y cupos

    opt Reserva con alojamiento
        API->>DB: Validar inventario hotelero por fecha
    end

    API->>DB: Iniciar operación transaccional
    API->>DB: Bloquear/controlar disponibilidad
    API->>DB: Calcular y guardar precios históricos
    API->>DB: Crear Reservation en pending

    DB-->>API: Reserva creada
    API-->>Front: Reserva + total + vencimiento
```

### Reglas principales

- el backend calcula el total;
- el frontend no puede imponer precios;
- la reserva nace en `pending`;
- la disponibilidad crítica se maneja transaccionalmente;
- una reserva compuesta no debe quedar parcialmente creada;
- los precios históricos se conservan mediante snapshots.

---

# 💳 Flujo de pago

```mermaid
sequenceDiagram

    actor Cliente
    participant Front as React + TypeScript
    participant Culqi
    participant API as ASP.NET Core API
    participant DB as PostgreSQL
    participant Resend

    Cliente->>Front: Iniciar pago
    Front->>Culqi: Tokenización / Checkout
    Culqi-->>Front: Token / resultado inicial

    Front->>API: Solicitar procesamiento
    API->>DB: Obtener reserva y monto oficial
    API->>Culqi: Crear / procesar pago
    Culqi-->>API: Resultado

    Culqi-->>API: Webhook
    API->>API: Validar autenticidad + idempotencia
    API->>DB: Actualizar Payment
    API->>DB: pending -> confirmed
    API->>Resend: Enviar confirmación
```

### Regla fundamental

```text
pending -> confirmed
```

solo ocurre después de validar un pago exitoso.

El administrador no puede sustituir esa validación mediante un cambio manual de estado.

---

# 🔐 Seguridad

## Identidad

```text
Módulo Identity propio (PBKDF2 / PasswordHasherService)
JWT RS256 + Refresh Tokens con rotación y detección de reúso
Google OAuth 2.0 / OpenID Connect con PKCE (S256)
```

La política implementada incluye access tokens de corta duración (5 min), refresh tokens persistidos con rotación/revocación, cookies seguras + cabecera CSRF y cierre de sesión por token.

## Autorización

RBAC inicial:

```text
client
admin
```

Los endpoints administrativos requieren rol `admin`.

## API

Se aplicarán:

- HTTPS;
- JWT;
- CORS restrictivo;
- rate limiting;
- validación de entrada;
- autorización por recurso;
- `ProblemDetails`;
- logging estructurado;
- `CorrelationId`;
- OpenAPI;
- protección de endpoints administrativos.

## Pagos

El backend:

- calcula el importe oficial;
- no confía en importes enviados desde React;
- no almacena datos sensibles completos de tarjetas;
- valida eventos de Culqi;
- aplica idempotencia;
- conserva identificadores externos;
- confirma la reserva únicamente después de un pago válido.

## Secretos

En AWS (`ADR-020`), los secretos viven en **AWS Secrets Manager** (`dmgotravel/prod/api`) y se inyectan como variables de entorno al contenedor EC2 mediante su rol IAM (las credenciales de AWS para S3/Secrets Manager nunca se pasan como claves estáticas). En desarrollo local se usan variables de entorno o `appsettings.Local.json` (ignorado por Git):

```text
ConnectionStrings__DefaultConnection

Jwt__PrivateKeyPem
Jwt__Issuer
Jwt__Audience

Culqi__PublicKey
Culqi__SecretKey
Culqi__WebhookSecret

Resend__ApiKey
Resend__WebhookSecret

GoogleOAuth__ClientId
GoogleOAuth__ClientSecret

Media__Provider=S3
S3Media__BucketName
S3Media__Region=us-east-2
S3Media__KeyPrefix=media/
```

> Nunca deben almacenarse secretos reales en GitHub ni en imágenes Docker (`RS02`). Ver contrato completo en [`specs/015-aws-deployment/contracts/runtime-config-contract.md`](./specs/015-aws-deployment/contracts/runtime-config-contract.md).

---

# 🗄️ Persistencia y concurrencia

El acceso a datos será:

```text
React + TypeScript
        |
        v
ASP.NET Core REST API
        |
        v
Entity Framework Core
        |
        v
Npgsql
        |
        v
PostgreSQL 16 / Amazon RDS (privado, TLS)
```

El frontend **no accede directamente** a PostgreSQL ni a ningún servicio de datos; todo acceso pasa por la API.

## Procesos críticos

Las operaciones de reserva deberán utilizar:

- transacciones;
- estrategia explícita de concurrencia;
- restricciones de base de datos;
- índices;
- idempotencia;
- rollback ante fallos.

Ejemplo conceptual:

```text
BEGIN TRANSACTION

validar salida turística
validar cupos
bloquear/controlar disponibilidad

SI incluye hotel:
    validar check-in/check-out
    validar inventario por fecha
    bloquear/controlar inventario

calcular total en backend
guardar snapshots
crear reserva y componentes

COMMIT
```

Ante cualquier fallo:

```text
ROLLBACK
```

El objetivo es evitar:

- sobreventa;
- reservas parciales;
- doble liberación de inventario;
- confirmaciones duplicadas;
- inconsistencias entre tour y hotel.

---

# ☁️ Infraestructura y despliegue (AWS · `us-east-2` + Edge `us-east-1`)

La infraestructura productiva se despliega en **AWS `us-east-2` (Ohio)** para los recursos regionales (en cumplimiento de la SCP organizacional de la cuenta AWS `057122764582`, manteniendo portabilidad vía `var.aws_region` hacia regiones como `sa-east-1`) y en **`us-east-1`** para los servicios globales de borde (**CloudFront**, **AWS WAFv2** y certificado **ACM** de CloudFront), según [`ADR-020`](./docs/01-analisis-de-sistema/07-desiciones-arquitectonicas.md) y [`specs/015-aws-deployment/`](./specs/015-aws-deployment/spec.md), sirviendo frontend y API bajo un **único dominio** (*same-origin*):

```text
Usuario -> Amazon Route 53 -> Amazon CloudFront + AWS WAF (HTTPS)
                                 |-- /* (default)        -> S3 Frontend privado (OAC) -> React + TypeScript
                                 '-- /api/*, /health     -> Application Load Balancer (HTTPS)
                                                               |
                                                               v
                                                         Amazon EC2 (Docker · ASP.NET Core 10 · :8080)
                                                               |-- Amazon RDS PostgreSQL 16 (privado, KMS)
                                                               |-- Amazon S3 Multimedia (privado, IAM)
                                                               |-- AWS Secrets Manager & CloudWatch
                                                               '-- Culqi / Resend / Google OAuth 2.0 (vía NAT)

GitHub Actions (OIDC) -> Amazon ECR (SHA) -> AWS Systems Manager -> Amazon EC2
```

- **Seguridad perimetral y red**: S3 privado + OAC, RDS en subredes privadas, Security Groups encadenados por origen, IAM de mínimo privilegio, EC2 sin SSH público y secretos solo en Secrets Manager.
- **Componentes evolutivos**: Redis (`ADR-019`) y RabbitMQ (`ADR-018`) permanecen listos en el código; en v1 AWS se opera en modo `Memory` / `InProcess`.

📄 [Arquitectura de despliegue](./docs/02-arquitectura/arquitectura-de-despliegue.md) · [Quickstart / Runbook AWS](./specs/015-aws-deployment/quickstart.md) · [Contratos de despliegue](./specs/015-aws-deployment/contracts/)

---

# 🧠 Metodología de implementación

La implementación está prevista mediante **Spec-Driven Development (SDD)** apoyado en **GitHub Spec Kit** y desarrollo asistido por IA.

La documentación actual actuará como fuente de verdad global:

```text
README
   |
   v
Análisis del sistema
   |
   v
Arquitectura + ADR
   |
   v
Constitution
   |
   v
Feature Specs
   |
   v
Plan
   |
   v
Tasks
   |
   v
Implementación
   |
   v
Pruebas y convergencia
```

Flujo previsto:

```text
constitution
    ↓
specify
    ↓
clarify
    ↓
plan
    ↓
tasks
    ↓
analyze
    ↓
implement
    ↓
converge
```

> La metodología SDD activa utiliza **GitHub Spec Kit** en `.specify/memory/constitution.md` (`v1.2.0`, alineada con AWS `ADR-020`) y `specs/001`–`015` (índice en [`specs/README.md`](./specs/README.md)). La carpeta `sdd/` se conserva como archivo histórico de análisis, contratos y especificación inicial (`001`–`013`) y aloja el contrato canónico OpenAPI 3.1 (`sdd/diseno/openapi/dmgo-api-v1.yaml`).

---

# 🗂️ Estructura del repositorio

```text
DMGoTravelll/
│
├── README.md
├── DMGoTravel.slnx
├── docker-compose.yml
├── .env.example
├── .github/workflows/ci.yml
│
├── src/
│   ├── DMGoTravel.Api/
│   ├── DMGoTravel.Application/
│   ├── DMGoTravel.Domain/
│   └── DMGoTravel.Infrastructure/
│
├── tests/
│   ├── DMGoTravel.Domain.Tests/
│   ├── DMGoTravel.ArchitectureTests/
│   ├── DMGoTravel.Api.IntegrationTests/
│   ├── k6/
│   └── quality/
│
├── frontend-peru-premium/          # SPA React 19 + TypeScript + Vite + Vitest + Playwright
│
├── .specify/                       # Constitución activa v1.2.0 (AWS ADR-020), feature.json y plantillas Spec Kit
├── specs/                          # Especificaciones Spec Kit activas (001–015, incl. 015-aws-deployment)
├── sdd/                            # Archivo histórico SDD (001–013), contratos y OpenAPI 3.1 canónico
│   ├── auditoria/
│   ├── contratos/
│   ├── diseno/openapi/dmgo-api-v1.yaml
│   └── specs/
│
└── docs/
    ├── 01-analisis-de-sistema/
    ├── 02-arquitectura/
    ├── 03-diseño-de-software/
    ├── 04-modelo-C4/
    └── 05-validacion-sprint2/
```

---

# 📚 Documentación

## Análisis del sistema

| N.º | Documento | Contenido |
|---:|---|---|
| 01 | [Actores del sistema](./docs/01-analisis-de-sistema/01-actores_del_sistema.md) | Actores humanos, servicios externos y automatización. |
| 02 | [Historias de usuario](./docs/01-analisis-de-sistema/02-historias-del-usuario.md) | Historias, prioridades y criterios de aceptación. |
| 03 | [Requisitos funcionales](./docs/01-analisis-de-sistema/03-requisitos-funcionales.md) | Requisitos, reglas de negocio y trazabilidad. |
| 04 | [Atributos de calidad](./docs/01-analisis-de-sistema/04-atributos-de-calidad.md) | Rendimiento, seguridad, integridad, mantenibilidad y testabilidad. |
| 05 | [Restricciones](./docs/01-analisis-de-sistema/05-restricciones.md) | Tecnologías obligatorias, seguridad, persistencia y despliegue. |
| 06 | [Drivers arquitectónicos](./docs/01-analisis-de-sistema/06-driver-arquitectonicas.md) | Drivers que condicionan la arquitectura. |
| 07 | [Decisiones arquitectónicas](./docs/01-analisis-de-sistema/07-desiciones-arquitectonicas.md) | ADR oficiales del proyecto. |
| 08 | [Mediciones de atributos de calidad](./docs/01-analisis-de-sistema/08-mediciones-de-atributos-de-calidad.md) | Plan y métricas AC01–AC12. |

## Arquitectura y validación

| Documento | Contenido |
|---|---|
| [Arquitectura inicial](./docs/02-arquitectura/arquitectura-inicial.md) | Vista general de la solución. |
| [Estilo arquitectónico](./docs/02-arquitectura/estilo-arquitectonico.md) | Cliente-Servidor, Monolito Modular, Clean Architecture y CQRS. |
| [Enfoque arquitectónico](./docs/02-arquitectura/enfoque-arquitectonico.md) | Capas, dependencias y flujo interno. |
| [Arquitectura de despliegue](./docs/02-arquitectura/arquitectura-de-despliegue.md) | AWS `us-east-2` + Edge `us-east-1` (CloudFront + WAF, S3, ALB, EC2, RDS, Secrets Manager, CloudWatch, ECR, SSM). |
| [Análisis de BD y caché](./docs/05-validacion-sprint2/01-analisis-bd-y-cache.md) | Índices PostgreSQL 16, `EXPLAIN ANALYZE` y caché Decorator. |
| [Evidencias de validación Sprint 2](./docs/05-validacion-sprint2/02-evidencias-atributos-calidad.md) | Resultados xUnit, k6 y matriz AC01–AC12. |

---

# 🧭 Decisiones arquitectónicas

| ADR | Decisión | Estado |
|---|---|:---:|
| **ADR-001** | Monolito Modular con ASP.NET Core | ✅ |
| **ADR-002** | Clean Architecture | ✅ |
| **ADR-003** | CQRS + MediatR | ✅ |
| **ADR-004** | PostgreSQL + Supabase | 🔁 Parcialmente reemplazada por ADR-020 (RDS) |
| **ADR-005** | Trabajos en segundo plano (`BackgroundService` + Outbox) | 🔁 Evolucionada por ADR-018 |
| **ADR-006** | Cloudflare R2 | 🔁 Reemplazada por ADR-020 (Amazon S3) |
| **ADR-007** | Culqi | ✅ |
| **ADR-008** | Resend | ✅ |
| **ADR-009** | Identity + JWT + Google OAuth 2.0 / OIDC | ✅ |
| **ADR-010** | Borrado lógico | ✅ |
| **ADR-011** | Snapshots de precios | ✅ |
| **ADR-012** | React + TypeScript + Vite + Vercel | 🔁 Parcialmente reemplazada por ADR-020 (S3 + CloudFront) |
| **ADR-013** | Docker + Render | 🔁 Parcialmente reemplazada por ADR-020 (EC2 + ALB) |
| **ADR-014** | Cloudflare DNS + Proxy/WAF para la API | 🔁 Reemplazada por ADR-020 (Route 53 + CloudFront + WAF) |
| **ADR-015** | OpenAPI | ✅ |
| **ADR-016** | ProblemDetails | ✅ |
| **ADR-017** | API Gateway independiente | ⏸️ Diferida |
| **ADR-018** | RabbitMQ + Transactional Outbox (con fallback `InProcess`) | ✅ |
| **ADR-019** | Redis Caché Distribuida Pública (`RP06` + fail-open) | ✅ |
| **ADR-020** | Despliegue AWS `us-east-2` + Edge `us-east-1` (CloudFront + WAF, S3, ALB, EC2, RDS, ECR, SSM, OIDC) | ✅ |

### API Gateway

DMGOTRAVEL **no implementará un API Gateway independiente en la primera versión**.

La entrada a la API será:

```text
Internet
   |
Amazon CloudFront + AWS WAF
   |
Application Load Balancer
   |
ASP.NET Core REST API (EC2 Docker)
```

La decisión podrá revisarse si en el futuro aparecen:

- múltiples backends;
- BFF;
- microservicios;
- APIs especializadas;
- necesidades avanzadas de routing.

📄 [Ver ADR completas](./docs/01-analisis-de-sistema/07-desiciones-arquitectonicas.md)

---

# 🛣️ Roadmap

## Fase 1 — Análisis

- [x] Actores.
- [x] Historias de usuario.
- [x] Criterios de aceptación.
- [x] Requisitos funcionales.
- [x] Reglas de negocio.
- [x] Atributos de calidad.
- [x] Restricciones.

## Fase 2 — Arquitectura

- [x] Drivers arquitectónicos.
- [x] ADR.
- [x] Cliente-Servidor.
- [x] Monolito Modular.
- [x] Clean Architecture.
- [x] CQRS.
- [x] Arquitectura inicial.
- [x] Arquitectura de despliegue.

## Fase 3 — SDD y diseño técnico

- [x] Crear Constitution activa (`.specify/memory/constitution.md` v1.2.0) y archivo histórico (`sdd/constitution.md`).
- [x] Definir specs por feature (`specs/001`–`015` y línea base histórica `sdd/specs/001`–`013`).
- [x] Modelo de dominio y modelo entidad-relación (`sdd/diseno/modelo-datos.md`).
- [x] Diseño de disponibilidad turística e inventario hotelero.
- [x] Modelo de pagos y devoluciones.
- [x] Contrato REST / OpenAPI (`sdd/diseno/openapi/dmgo-api-v1.yaml`).
- [x] Estrategia de access/refresh tokens, errores (`ProblemDetails`) y concurrencia (`RowVersion` / `ETag`).

## Fase 4 — Backend

- [x] Crear solución .NET 10 (`DMGoTravel.slnx`).
- [x] `Domain`, `Application`, `Infrastructure` y `Api` (Presentation).
- [x] EF Core 10 + Npgsql + 8 migraciones PostgreSQL.
- [x] Módulo `Identity` + JWT RS256 + refresh tokens + RBAC.
- [x] CQRS / MediatR + FluentValidation.
- [x] Workers en segundo plano (`BackgroundService` + PostgreSQL Outbox).
- [x] OpenAPI 3.1 (`/openapi/v1.yaml`, `/swagger`) y `ProblemDetails`.

## Fase 5 — Frontend (`frontend-peru-premium`)

- [x] Crear React 19 + TypeScript + Vite + Tailwind CSS.
- [x] Diseño responsive editorial.
- [x] Autenticación, Catálogo, Hoteles, Movilidad, Reserva, Checkout Culqi, Perfil, Historial y Panel administrativo.

## Fase 6 — Integraciones

- [x] Culqi (adaptadores HTTP `CulqiHttpPaymentGateway`, `CulqiHttpRefundGateway` y webhook HMAC).
- [x] Resend (`ResendHttpEmailSender`, outbox y webhook Svix).
- [x] Google OAuth 2.0 / OIDC con PKCE (`GoogleOAuthService`).
- [ ] Amazon S3 Multimedia (`S3MediaStorage` sobre `IMediaStorage` — `specs/015-aws-deployment`; localmente `LocalSandboxMediaStorage`).

## Fase 7 — Calidad

- [x] Pruebas unitarias (`DMGoTravel.Domain.Tests` — 38 casos).
- [x] Pruebas de integración (`DMGoTravel.Api.IntegrationTests` — 79 casos contra PostgreSQL 16).
- [x] Pruebas de arquitectura (`DMGoTravel.ArchitectureTests` — 3 casos).
- [x] Pruebas de concurrencia (AC07) y alta disponibilidad local (`verify-ac02-ac03-ha.ps1`).
- [x] Pruebas de seguridad (`verify-ac04-ac08.ps1`, OWASP ZAP).
- [x] Pruebas de rendimiento (k6 hasta 2,000 VUs) y E2E Playwright.

## Fase 8 — DevOps

- [x] Docker Compose local (PostgreSQL 16).
- [x] GitHub Actions (`.github/workflows/ci.yml`).
- [x] Variables de entorno (`.env.example`) y Health Check (`/health`).
- [x] `Dockerfile` multi-stage (.NET 10, usuario no-root) y `.dockerignore` listos para Amazon ECR / EC2.
- [ ] Despliegue productivo en AWS `us-east-2` + Edge `us-east-1` (`specs/015-aws-deployment`: Terraform, OIDC, ECR, SSM, CloudFront + WAF, S3, ALB, EC2, RDS).

---

# 📐 Convenciones

## API

Versión inicial:

```text
/api/v1/...
```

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

## Estados de reserva

```text
pending
confirmed
completed
cancelled
```

```mermaid
stateDiagram-v2
    [*] --> pending

    pending --> confirmed: Pago validado
    pending --> cancelled: Cliente cancela
    pending --> cancelled: Vencimiento automático

    confirmed --> completed: Servicio finalizado
    confirmed --> cancelled: Cancelación administrativa según política

    completed --> [*]
    cancelled --> [*]
```

## Roles iniciales

```text
client
admin
```

## Datos

- PostgreSQL como fuente de verdad.
- Migraciones mediante EF Core.
- Fechas de servidor en UTC.
- Soft delete cuando corresponda.
- Restricciones e índices a nivel de base de datos.
- Snapshots para precios históricos.
- Operaciones críticas dentro de transacciones.

## Git

Convención sugerida de ramas:

```text
feature/nombre-feature
fix/nombre-correccion
docs/nombre-documentacion
```

Conventional Commits:

```text
feat:
fix:
docs:
refactor:
test:
chore:
ci:
```

---

# 🔮 Evolución arquitectónica

La primera versión prioriza simplicidad, consistencia y bajo costo operativo.

```text
Monolito Modular
      |
      v
Optimización del monolito
      |
      v
Escalado vertical / horizontal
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
      |
      v
Microservicios
solo si existe una necesidad técnica real
```

> En la primera versión AWS (`ADR-020`), Redis (`ADR-019`) y RabbitMQ (`ADR-018`) permanecen preparados como componentes evolutivos (modo `Memory` / `InProcess`). Microservicios, API Gateway independiente, Kafka o Kubernetes siguen excluidos salvo una nueva decisión arquitectónica que los justifique.

---

# 👨‍💻 Autor

<div align="center">

### Camilo Conde

**Ingeniería de Sistemas**

Arquitectura, análisis y desarrollo de **DMGOTRAVEL**

**Ayacucho, Perú**

</div>

---

<div align="center">

## 🌎 DMGOTRAVEL

**React · TypeScript · Vite · ASP.NET Core · Modular Monolith · Clean Architecture · CQRS · PostgreSQL**

</div>
