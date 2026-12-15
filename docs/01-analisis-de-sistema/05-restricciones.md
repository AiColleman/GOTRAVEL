# 05. Restricciones del sistema

## Propósito

Las restricciones limitan las alternativas tecnológicas, arquitectónicas u operativas permitidas en **DMGOTRAVEL**.

Estas restricciones constituyen decisiones obligatorias para la implementación inicial y deben mantenerse consistentes con los requisitos, atributos de calidad, drivers arquitectónicos, ADR y documentación de arquitectura.

---

# 1. Restricciones tecnológicas y arquitectónicas

| ID | Restricción | Descripción |
|---|---|---|
| **RC01** | Aplicación web | DMGOTRAVEL debe ser accesible desde navegador web. |
| **RC02** | Frontend | La interfaz cliente y administrativa se implementará con **React + TypeScript**, utilizando **Vite** como herramienta de desarrollo y construcción. |
| **RC03** | Backend | El backend se implementará con **ASP.NET Core y C#**. |
| **RC04** | Estilo de backend | La solución backend se desplegará inicialmente como **Monolito Modular**. |
| **RC05** | Enfoque interno | El backend aplicará **Clean Architecture**. |
| **RC06** | API | Frontend y backend se comunicarán mediante una **API REST** sobre **HTTPS** y **JSON**. |
| **RC07** | CQRS | Los casos de uso principales se organizarán mediante Commands y Queries utilizando **MediatR**. |
| **RC08** | Validación | Las validaciones de entrada se implementarán de manera consistente utilizando **FluentValidation** o mecanismos equivalentes definidos por la solución. |
| **RC09** | Persistencia | La base de datos relacional será **PostgreSQL**. |
| **RC10** | ORM | El acceso principal a persistencia se implementará con **Entity Framework Core** y **Npgsql**. |
| **RC11** | Proveedor gestionado | PostgreSQL 16 se aloja en **Amazon RDS** (subredes privadas, cifrado KMS, TLS obligatorio) según **ADR-020** (reemplaza a Supabase). |
| **RC12** | Autenticación | La API utilizará **ASP.NET Core Identity + JWT**; no se utilizarán sesiones de servidor como mecanismo principal entre React y la API. |
| **RC13** | OAuth / OIDC | La autenticación social inicial utilizará **Google OAuth 2.0 / OpenID Connect**. |
| **RC14** | Pagos | La pasarela de pago inicial será **Culqi**. |
| **RC15** | Correo | El servicio de correo transaccional será **Resend**. |
| **RC16** | Multimedia | Las imágenes y archivos multimedia se almacenarán en un bucket privado de **Amazon S3**, accedido por el backend con IAM (ADR-020, reemplaza a Cloudflare R2). |
| **RC17** | Background Jobs | Los trabajos persistentes y programados se ejecutan como `BackgroundService` sobre el *Transactional Outbox* de PostgreSQL, con RabbitMQ opcional (ADR-018, que evoluciona ADR-005/Hangfire). En AWS v1 se usa el modo `InProcess`. |
| **RC18** | Hosting frontend | El frontend React + TypeScript se publica en un bucket privado de **Amazon S3** servido por **Amazon CloudFront** mediante OAC (ADR-020). |
| **RC19** | Hosting backend | El backend ASP.NET Core se despliega como contenedor Docker en **Amazon EC2** (región `us-east-2`) detrás de un **Application Load Balancer** (ADR-020). |
| **RC20** | DNS y perímetro | **Amazon Route 53** administra el DNS. **Amazon CloudFront + AWS WAF** es el único punto de entrada público para frontend y API (mismo dominio), con TLS, reglas gestionadas y *rate limiting* (ADR-020). |
| **RC21** | Contenedores | El backend deberá ser ejecutable mediante **Docker**. |
| **RC22** | Versionamiento | El código y documentación se gestionarán mediante **Git y GitHub**. |
| **RC23** | API Gateway futuro | No se implementará un API Gateway independiente en la primera versión. Su incorporación requerirá una nueva ADR que demuestre una necesidad arquitectónica real. |

---

# 2. Restricciones de seguridad

| ID | Restricción |
|---|---|
| **RS01** | Todo tráfico público debe utilizar HTTPS. |
| **RS02** | Los secretos no pueden almacenarse en el repositorio. |
| **RS03** | Los endpoints administrativos requieren rol `admin`. |
| **RS04** | No existe registro público de administradores. |
| **RS05** | Los clientes solo pueden acceder a sus propios recursos privados. |
| **RS06** | El backend no puede confiar en precios ni totales calculados por el frontend. |
| **RS07** | DMGOTRAVEL no almacenará datos sensibles completos de tarjetas. |
| **RS08** | Los Webhooks de pago deben validarse mediante el mecanismo oficial definido por Culqi. |
| **RS09** | Las operaciones de pago deben ser idempotentes. |
| **RS10** | Los archivos cargados deben validarse antes de almacenarse. |
| **RS11** | CORS deberá permitir únicamente los orígenes autorizados de DMGOTRAVEL en producción. |
| **RS12** | Los endpoints públicos deberán aplicar rate limiting cuando corresponda. |

---

# 3. Restricciones de persistencia

| ID | Restricción |
|---|---|
| **RP01** | Reservas, pagos y auditoría deben almacenarse en PostgreSQL. |
| **RP02** | Los procesos críticos de disponibilidad deben utilizar transacciones. |
| **RP03** | Los registros históricos no deben depender del precio actual del catálogo. |
| **RP04** | Los registros que requieran conservar historial utilizarán borrado lógico. |
| **RP05** | Las migraciones de Entity Framework Core deben versionarse. |
| **RP06** | La disponibilidad no puede depender exclusivamente de una caché en memoria. |
| **RP07** | El frontend no tendrá acceso directo a PostgreSQL ni a ningún servicio de datos; todo acceso pasa por la API. |
| **RP08** | Las fechas persistidas por el backend deberán almacenarse de forma consistente en UTC. |

---

# 4. Restricciones de despliegue

La infraestructura productiva se despliega en **AWS `us-east-2`** según **ADR-020** y [`arquitectura-de-despliegue.md`](../02-arquitectura/arquitectura-de-despliegue.md). Un único dominio, servido por CloudFront, enruta el frontend y la API.

```text
Usuario
   |
   v
dmgotravel.com  (Amazon Route 53)
   |
   v
Amazon CloudFront + AWS WAF  (TLS, reglas gestionadas, rate limiting)
   |-- /*                 -> S3 frontend privado (OAC) -> React + TypeScript (Vite)
   '-- /api/*, /health    -> Application Load Balancer (HTTPS)
                                 |
                                 v
                           Amazon EC2 (Docker) -> ASP.NET Core REST API, Monolito Modular
                                 |
                                 +--> Amazon RDS PostgreSQL 16 (privado)
                                 +--> Amazon S3 multimedia (privado, IAM)
                                 +--> AWS Secrets Manager / Amazon CloudWatch
                                 +--> Culqi / Resend / Google OAuth 2.0 (salida por NAT)
```

### Reglas

- CloudFront + WAF es el único punto de entrada público; el ALB solo acepta tráfico de CloudFront y la instancia EC2 solo del ALB.
- Los buckets S3 (frontend y multimedia) bloquean todo acceso público.
- RDS reside en subredes privadas y exige TLS.
- La instancia EC2 no expone SSH; la administración se hace con AWS Systems Manager.
- El frontend consume la API por rutas relativas (`/api/v1`), en el mismo origen.
- ASP.NET Core sigue siendo el único backend de negocio; CloudFront, WAF y el ALB no contienen lógica de negocio.
- Los secretos de ejecución residen en AWS Secrets Manager; GitHub Actions accede a AWS solo mediante OIDC.
- No se implementa un API Gateway independiente.

---

# 5. Restricciones de alcance

Para la primera versión:

- no se utilizarán microservicios;
- no se utilizará un API Gateway independiente;
- no se utilizará SQL Server;
- no se utilizará Laravel;
- no se utilizará Laravel Sanctum;
- no se utilizará Laravel Socialite;
- no se utilizará Laravel Scheduler;
- no se utilizarán sesiones PHP;
- no se almacenarán imágenes en el filesystem local del backend;
- no se utilizará el frontend como fuente oficial para cálculos financieros;
- no se utilizará el frontend como acceso directo a la base de datos;
- no se introducirán Redis, RabbitMQ, Kafka o Kubernetes sin una necesidad arquitectónica documentada;
- no se separarán módulos del monolito en servicios independientes sin una nueva ADR.

---

# 6. Stack tecnológico obligatorio

```text
Frontend
  React
  TypeScript
  Vite
  Amazon S3 + Amazon CloudFront

Backend
  ASP.NET Core
  C#
  Monolito Modular
  Clean Architecture
  CQRS
  MediatR
  FluentValidation
  BackgroundService + Transactional Outbox (ADR-018)

Security
  ASP.NET Core Identity
  JWT
  Google OAuth 2.0 / OpenID Connect
  RBAC
  AWS WAF + IAM de mínimo privilegio

Persistence
  PostgreSQL 16
  Amazon RDS
  Entity Framework Core
  Npgsql

Integrations
  Culqi
  Resend
  Amazon S3 (multimedia)

Infrastructure (AWS us-east-2, ADR-020)
  Docker
  Amazon EC2 + Application Load Balancer
  Amazon Route 53
  Amazon CloudFront + AWS WAF
  AWS Secrets Manager
  Amazon CloudWatch
  Amazon ECR + AWS Systems Manager
  GitHub Actions (OIDC) + Terraform
```

---

# 7. Cambios de restricciones

Cualquier modificación importante deberá registrarse mediante una nueva decisión arquitectónica.

Ejemplos:

- cambiar PostgreSQL por otro motor;
- sustituir Culqi;
- mover el backend a otro proveedor;
- sustituir el esquema de workers `BackgroundService` + Transactional Outbox (`ADR-018`);
- introducir microservicios;
- incorporar un API Gateway;
- modificar la estrategia de autenticación;
- sustituir React, TypeScript o Vite;
- cambiar la topología AWS (CloudFront, EC2, RDS, S3) definida en ADR-020.

Una restricción no debe modificarse de manera silenciosa en un documento aislado.

Cuando una restricción cambie, deberán revisarse también:

1. requisitos afectados;
2. atributos de calidad;
3. drivers arquitectónicos;
4. ADR;
5. README principal;
6. diagramas;
7. especificaciones de Spec Kit que dependan de la decisión.
