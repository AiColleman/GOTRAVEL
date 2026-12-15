# Feature Specification: Despliegue productivo en AWS (us-east-2 + Edge us-east-1)

**Feature Branch**: `015-aws-deployment`

**Created**: 2026-12-10

**Status**: Ready for Implementation

**Input**: User description: "Voy a implementar esta arquitectura (diagrama GOTRAVEL · Diagrama de despliegue: AWS sa-east-1, Route 53, CloudFront + WAF, S3 frontend con OAC, ALB, EC2 con Docker y ASP.NET Core 10, RDS PostgreSQL 16, S3 multimedia, Secrets Manager, CloudWatch, GitHub Actions con OIDC, ECR y Systems Manager), prepara la documentación."

**Decisión de referencia**: [`ADR-020`](../../docs/01-analisis-de-sistema/07-desiciones-arquitectonicas.md) · Constitución `v1.2.0` · Diagrama [`img/DMGOTRAVEL-despliegue-aws.jpg`](../../img/DMGOTRAVEL-despliegue-aws.jpg) · Arquitectura [`docs/02-arquitectura/arquitectura-de-despliegue.md`](../../docs/02-arquitectura/arquitectura-de-despliegue.md)

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Acceso público seguro por un único dominio HTTPS (Priority: P1)

Como visitante o cliente de DMGOTRAVEL, quiero abrir la web y usar todas sus funciones desde un único dominio HTTPS rápido y protegido, sin notar diferencias funcionales respecto al sistema actual.

**Why this priority**: Sin un punto de entrada público seguro no existe producción. Reúne frontend y API en el mismo origen, lo que además simplifica cookies de sesión y elimina CORS.

**Independent Test**: Abrir `https://<dominio>` y navegar por catálogo, detalle, acceso y una ruta profunda del SPA recargando la página; llamar a `https://<dominio>/health` y a un endpoint público `/api/v1/...`; intentar acceder directamente al bucket del frontend y al balanceador sin pasar por la CDN.

**Acceptance Scenarios**:

1. **Given** el dominio configurado y la CDN desplegada, **When** un usuario abre `https://<dominio>` o cualquier ruta del SPA (p. ej. `/tours/xyz`) y recarga, **Then** recibe la aplicación React con HTTP 200 sobre TLS ≥ 1.2.
2. **Given** una petición `http://`, **When** llega a la CDN, **Then** se redirige permanentemente a `https://`.
3. **Given** una petición a `/api/v1/...` que produce un `404` o `403` `ProblemDetails` en el backend, **When** atraviesa la CDN, **Then** el cliente recibe exactamente ese código y cuerpo (no el `index.html` del SPA).
4. **Given** un intento de leer un objeto del bucket del frontend por su URL S3 o de invocar el balanceador directamente, **When** la petición no procede de la CDN, **Then** se deniega.
5. **Given** un cliente que supera el umbral de peticiones por IP o envía patrones maliciosos conocidos, **When** la petición llega al WAF, **Then** se bloquea sin alcanzar el backend.

---

### User Story 2 - Backend y base de datos gestionados con comportamiento de negocio idéntico (Priority: P1)

Como responsable del negocio, quiero que el backend y la base de datos funcionen en infraestructura gestionada y privada con los secretos protegidos, manteniendo exactamente las reglas de reservas, pagos, vencimientos, notificaciones e identidad de `001`–`014`.

**Why this priority**: Es el núcleo transaccional. Cualquier regresión afecta dinero, inventario o identidad.

**Independent Test**: Desplegar la imagen, ejecutar migraciones, recorrer el flujo reserva → pago sandbox Culqi → webhook → confirmación → correo, dejar vencer otra reserva pendiente y verificar su cancelación en ≤ 60 s; comprobar que la base de datos no es alcanzable desde Internet.

**Acceptance Scenarios**:

1. **Given** el contenedor del backend en ejecución, **When** se consulta `/health`, **Then** responde `200` con `postgres.status = healthy`, `cache.provider = Memory` y `messaging.provider = InProcess`.
2. **Given** la base de datos productiva, **When** se intenta conectar desde fuera de la VPC o sin TLS, **Then** la conexión es rechazada.
3. **Given** un pago Culqi válido, **When** llega el webhook firmado por el dominio público, **Then** la reserva pasa a `confirmed` exactamente una vez y se encola el correo de confirmación.
4. **Given** una reserva `pending` vencida, **When** transcurre la ventana de pago, **Then** pasa a `cancelled` y libera cupos/inventario en ≤ 60 s, exactamente una vez.
5. **Given** que la instancia del backend se reemplaza, **When** el nuevo contenedor arranca, **Then** las sesiones activas (refresh tokens / Data Protection) siguen siendo válidas.
6. **Given** el repositorio, la imagen Docker y la configuración de CI, **When** se inspeccionan, **Then** no contienen ningún secreto real.

---

### User Story 3 - Multimedia durable fuera del servidor (Priority: P2)

Como administrador, quiero que las imágenes de tours, hoteles, habitaciones y movilidad que subo se conserven aunque el servidor se reemplace o se redespliegue, y que los visitantes solo vean las publicadas.

**Why this priority**: Hoy el almacenamiento local es efímero; perder imágenes degrada el catálogo, pero no rompe transacciones.

**Independent Test**: Subir una imagen de hotel, redesplegar/reemplazar el contenedor y verificar que `GET /api/v1/media/{assetId}` la sigue sirviendo; verificar que el bucket no permite lectura anónima.

**Acceptance Scenarios**:

1. **Given** una subida válida (JPG/PNG/WebP ≤ 5 MB, *magic bytes* correctos), **When** el administrador la guarda, **Then** el binario se almacena en el almacenamiento de objetos privado y sus metadatos en PostgreSQL.
2. **Given** un redespliegue o reemplazo de la instancia, **When** se solicita la imagen, **Then** se sirve con el mismo `Content-Type` y contenido.
3. **Given** una imagen no publicada, **When** un visitante anónimo la solicita, **Then** recibe `404` (regla de publicación de `012` intacta).
4. **Given** el almacenamiento de objetos no disponible temporalmente, **When** se solicita una imagen, **Then** la API responde con un error controlado `ProblemDetails` sin afectar al resto de endpoints.

---

### User Story 4 - Entrega continua segura y reversible (Priority: P2)

Como desarrollador, quiero que cada cambio aprobado en `main` se construya, pruebe y despliegue automáticamente (backend y frontend) sin credenciales de larga duración ni SSH, y poder volver a la versión anterior en minutos.

**Why this priority**: Reduce errores manuales y tiempo de recuperación; no es imprescindible para el primer arranque manual.

**Independent Test**: Hacer *merge* a `main`, observar el workflow: pruebas verdes → imagen en el registro con el SHA → frontend publicado → contenedor actualizado → `/health` 200. Lanzar el workflow manual con el SHA anterior y comprobar el *rollback*.

**Acceptance Scenarios**:

1. **Given** un push a `main` con CI verde, **When** termina el pipeline, **Then** la versión desplegada (imagen y frontend) corresponde a ese commit SHA.
2. **Given** pruebas fallidas, **When** corre el pipeline, **Then** no se publica ninguna imagen ni frontend.
3. **Given** una nueva imagen que no supera `/health` tras el arranque, **When** el script de despliegue lo detecta, **Then** restaura automáticamente el contenedor anterior y marca el despliegue como fallido.
4. **Given** el workflow manual con un SHA anterior, **When** se ejecuta, **Then** esa versión queda en producción sin reconstruir la imagen.
5. **Given** la configuración de GitHub, **When** se revisa, **Then** no existen *access keys* de AWS; la autenticación es federada (OIDC) y limitada a la rama `main` y al entorno `production`.

---

### User Story 5 - Observabilidad y alertas operativas (Priority: P3)

Como operador, quiero ver los logs del backend y recibir alertas cuando haya errores 5xx, instancias no sanas o recursos saturados, para reaccionar antes de que los usuarios lo noten.

**Why this priority**: Mejora la operación; el sistema funciona sin ella, pero a ciegas.

**Independent Test**: Generar una petición con error controlado y encontrarla en los logs centralizados; detener el contenedor y recibir la alerta de *target* no sano por correo.

**Acceptance Scenarios**:

1. **Given** el contenedor en ejecución, **When** escribe logs a consola, **Then** aparecen en el grupo de logs centralizado en ≤ 1 minuto, sin secretos ni datos de tarjeta.
2. **Given** el backend detenido o devolviendo 503, **When** el balanceador marca el destino como no sano, **Then** se envía una alerta por correo en ≤ 5 minutos.
3. **Given** uso de CPU, almacenamiento o conexiones de base de datos por encima del umbral, **When** se mantiene durante el periodo de evaluación, **Then** se dispara la alarma correspondiente.

---

### Edge Cases

- **Datos existentes en Supabase**: si ya hay datos productivos, se migran con `pg_dump`/`pg_restore` en una ventana de mantenimiento antes del cambio de DNS (ver `quickstart.md`). Si no existen, la base arranca vacía con migraciones EF Core + `AdminBootstrap`.
- **Propagación de DNS / TTL**: bajar el TTL de los registros actuales a 300 s al menos 24 h antes del corte.
- **Webhooks durante el corte**: Culqi y Resend reintentan; la idempotencia (`ProcessedWebhookEvent`) evita duplicados al cambiar la URL.
- **Google OAuth**: el *redirect URI* nuevo debe estar autorizado en Google Cloud Console antes del corte o el login con Google fallará.
- **Cookies de sesión antiguas** (emitidas por el dominio Render con `SameSite=None`): los usuarios deberán iniciar sesión de nuevo tras el corte; aceptable.
- **IP real del cliente**: tras CloudFront + ALB, `X-Forwarded-For` contiene varias IP; la API debe tomar la IP del cliente (no la del borde) para auditoría y *rate limiting*.
- **Subidas de 5 MB** no deben ser bloqueadas por la regla de tamaño de cuerpo del WAF.
- **Reinicio de la instancia EC2**: el contenedor se reinicia solo (`--restart unless-stopped`) con la última imagen desplegada.
- **Fallo del NAT Gateway**: se interrumpen las llamadas salientes (Culqi, Resend, Google); las operaciones afectadas fallan de forma controlada y el *outbox* reintenta los correos.
- **Certificados**: el certificado de CloudFront debe estar en `us-east-1`; el del ALB en `us-east-2` (región operativa por SCP organizacional; portable vía `var.aws_region`).

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: El sistema MUST servir frontend y API bajo un único dominio HTTPS a través de una CDN con WAF, redirigiendo HTTP a HTTPS y exigiendo TLS ≥ 1.2.
- **FR-002**: La CDN MUST enrutar `/api/*`, `/health`, `/openapi/*` y `/swagger*` al backend sin caché y reenviando cookies, cabeceras de autorización, `Idempotency-Key`, cabeceras de firma de webhooks y *query strings*; el resto MUST servirse desde el bucket privado del frontend.
- **FR-003**: Las rutas del SPA sin extensión MUST resolverse a `index.html` sin alterar las respuestas de error de la API.
- **FR-004**: El bucket del frontend y el bucket de multimedia MUST bloquear todo acceso público; el del frontend solo MUST ser legible por la CDN (OAC).
- **FR-005**: El balanceador MUST aceptar tráfico solo desde la CDN (lista de prefijos de origen de CloudFront + cabecera secreta de origen).
- **FR-006**: El backend MUST ejecutarse como un único contenedor Docker del monolito modular en una instancia EC2 sin acceso SSH público, alcanzable solo desde el balanceador.
- **FR-007**: La base de datos MUST ser PostgreSQL 16 gestionada, en subredes privadas, cifrada en reposo, con TLS obligatorio, copias automáticas ≥ 7 días y protección contra borrado.
- **FR-008**: El backend MUST almacenar multimedia en un bucket privado mediante un adaptador del puerto `IMediaStorage`, seleccionable por configuración (`Media:Provider = Local | S3`) y usando credenciales del rol de instancia.
- **FR-009**: Los secretos de ejecución MUST provenir de un gestor de secretos y nunca de Git, de la imagen Docker ni de variables de GitHub.
- **FR-010**: El pipeline MUST autenticarse en AWS mediante OIDC, construir y publicar la imagen etiquetada con el commit SHA (inmutable), publicar el frontend e invalidar la caché de `index.html`, y actualizar el contenedor mediante Systems Manager.
- **FR-011**: El despliegue MUST verificar `/health` tras arrancar la nueva versión y restaurar automáticamente la anterior si falla.
- **FR-012**: El pipeline MUST permitir desplegar manualmente un SHA existente (*rollback*) sin reconstruir.
- **FR-013**: Los logs del contenedor MUST centralizarse en CloudWatch con retención definida, y MUST existir alarmas para 5xx, *targets* no sanos, CPU, almacenamiento y conexiones de base de datos.
- **FR-014**: La API MUST resolver la IP real del cliente y el esquema HTTPS a partir de las cabeceras reenviadas por CloudFront y el ALB.
- **FR-015**: La infraestructura MUST definirse como código versionado (Terraform) reproducible por entorno.
- **FR-016**: En v1 AWS la caché MUST operar en modo `Memory` y la mensajería en modo `InProcess`, sin cambios de código; Redis y RabbitMQ quedan como evolución.
- **FR-017**: Las URLs de webhooks (Culqi, Resend) y el *redirect URI* de Google OAuth MUST apuntar al dominio público servido por la CDN.
- **FR-018**: Todas las reglas de negocio y contratos `/api/v1` de `001`–`014` MUST permanecer inalterados.

### Key Entities *(infrastructure)*

- **Distribución CDN**: punto de entrada único; orígenes, comportamientos, certificado, WAF.
- **Bucket frontend / Bucket multimedia**: almacenamiento de objetos privado.
- **Balanceador y target group**: entrada HTTPS al backend y *health check*.
- **Instancia de cómputo**: host Docker del monolito; rol IAM de instancia.
- **Base de datos**: instancia PostgreSQL gestionada; grupo de subredes; grupo de parámetros.
- **Secreto de aplicación**: documento JSON con secretos de ejecución.
- **Repositorio de imágenes**: imágenes versionadas por SHA.
- **Rol de despliegue federado**: identidad de GitHub Actions vía OIDC.

Detalle en [data-model.md](data-model.md).

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: 100% de las suites existentes (`Domain.Tests`, `ArchitectureTests`, `Api.IntegrationTests`, Vitest) pasan sin cambios funcionales.
- **SC-002**: Escaneo externo: 0 puertos abiertos en la instancia de cómputo y en la base de datos; el bucket del frontend y el de multimedia devuelven `403` a peticiones anónimas directas.
- **SC-003**: `p95 ≤ 500 ms` para lecturas públicas de catálogo medidas desde Lima con k6 (`tests/k6/baseline-ac01.js`) y `0%` de errores 5xx en la prueba base.
- **SC-004**: Tiempo de despliegue de `main` a producción ≤ 15 minutos; *rollback* a un SHA anterior ≤ 5 minutos.
- **SC-005**: 0 secretos detectados en el repositorio, la imagen y la configuración de GitHub (revisión con `gitleaks`/`trivy`).
- **SC-006**: 100% de imágenes subidas siguen disponibles tras reemplazar la instancia.
- **SC-007**: Alerta de *target* no sano recibida en ≤ 5 minutos tras detener el contenedor.
- **SC-008**: Flujo E2E reserva → pago sandbox → webhook → confirmación → correo completado con éxito en producción-staging.

## Assumptions

- El dominio (`dmgotravel.com` o el definitivo) está disponible y su zona DNS puede delegarse a Route 53.
- Se dispone de una cuenta AWS con facturación activa y permisos de administrador para el *bootstrap* inicial.
- Culqi, Resend y Google OAuth siguen siendo los proveedores externos (ADR-007, ADR-008, ADR-009).
- v1 acepta una única instancia de cómputo (sin alta disponibilidad de backend); la red en 2 AZ y el ALB preparan la evolución.
- La herramienta de IaC es Terraform (≥ 1.9, proveedor AWS ≥ 5.x); puede sustituirse por AWS CDK sin cambiar esta especificación.
- Se usará un entorno `production`; un entorno `staging` opcional puede replicarse con las mismas plantillas y otro `tfvars`.

## Out of Scope

- Kubernetes, ECS/EKS, Lambda, microservicios o API Gateway independiente.
- Activación de ElastiCache (Redis) y Amazon MQ (RabbitMQ) — evolución documentada.
- Auto Scaling Group, RDS Multi-AZ y despliegue *blue/green* — evolución documentada.
- Cambios de reglas de negocio, contratos `/api/v1` o UI.
