# Nivel 1 · Diagrama de contexto del sistema

> **Proyecto:** DMGOTRAVEL (`https://dmgotravell.lat`)  
> **Modelo:** C4 · Nivel 1 de 4 · **Estado:** Implementado y desplegado en AWS (`ADR-020`, `Specs 001`–`016`)

---

## 1. Objetivo

Mostrar **DMGOTRAVEL como una sola caja de software**: quiénes utilizan la plataforma de servicios turísticos en producción (`https://dmgotravell.lat`) y con qué sistemas externos y servicios gestionados de AWS interactúa, delimitando con precisión el alcance funcional del proyecto sin exponer todavía su división interna.

---

## 2. Diagrama

![Diagrama de contexto de DMGOTRAVEL](../../img/nivel1-contexto-dmgotravel.jpeg)

Las flechas indican el sentido principal de las interacciones de negocio e integración. Las personas se representan en azul oscuro (`#08427B`), el sistema en alcance en azul C4 (`#1168BD`), los proveedores SaaS externos en gris pizarra (`#475569`) y el servicio gestionado de objetos en AWS en azul oscuro con acento naranja (`#232F3E` / `#FF9900`).

---

## 3. Personas (usuarios)

| Persona | Rol en el sistema | Responsabilidades y operaciones |
|---|---|---|
| **Cliente / Viajero** | Visitante anónimo o usuario autenticado con rol `client`. | Explora sin autenticarse el catálogo público de tours, paquetes, insignias **«En Tendencia»**, hoteles aliados, disponibilidad nocturna y unidades de movilidad turística; se registra o inicia sesión con credenciales propias o **Google OAuth 2.0 (PKCE)**; crea reservas turísticas con alojamiento opcional, realiza pagos con **Culqi**, descarga su **Voucher Turístico Oficial en PDF con código QR firmado (`HMAC-SHA256`)**, cancela sus reservas pendientes, gestiona su perfil y solicita la baja lógica de su cuenta. |
| **Administrador** | Usuario autorizado con rol `admin`. | Gestiona ofertas turísticas, itinerarios, salidas y cupos; administra hoteles aliados, tipos de habitación, tarifas e inventario por noche; gestiona el catálogo informativo de movilidad y activos multimedia; opera reservas y casos de reembolso; consulta clientes, indicadores comerciales, exportaciones asíncronas CSV, bitácora de auditoría inmutable y el panel de observabilidad de infraestructura (`/admin/infraestructura`). |

El actor **Cliente / Viajero** unifica la navegación pública previa al inicio de sesión y las operaciones autenticadas de contratación y postventa. No existen portales externos para hoteleros, transportistas ni vendedores comisionistas: toda la operación comercial y de inventario se gobierna centralizadamente desde el panel administrativo de DMGOTRAVEL.

---

## 4. Sistemas en alcance y externos

| Sistema | Clasificación | Responsabilidad | Proveedor / Propietario |
|---|---|---|---|
| **DMGOTRAVEL** | Sistema en alcance (`https://dmgotravell.lat`). | Plataforma web y monolito modular de servicios turísticos en Perú. Gobierna identidad, catálogo, alojamiento nocturno, movilidad, reservas atómicas, validación idempotente de pagos/reembolsos, vouchers PDF+QR, notificaciones recuperables, reportes, exportaciones y auditoría sobre AWS (`ADR-020`). | Equipo del proyecto DMGOTRAVEL. |
| **Google Identity** | Sistema externo de identidad. | Provee autenticación federada mediante OAuth 2.0 / OpenID Connect con PKCE. DMGOTRAVEL valida la identidad devuelta y emite sus propios JWT RS256 y cookies `RefreshToken`. | Google Cloud Platform. |
| **Culqi** | Sistema externo de pagos. | Tokeniza medios de pago en el navegador, procesa cobros y reembolsos en soles (`PEN`) y notifica eventos asíncronos firmados que DMGOTRAVEL verifica antes de confirmar reservas. | Culqi. |
| **Resend** | Sistema externo de correo transaccional. | Entrega correos de verificación de cuenta, recuperación de acceso, confirmaciones de pago, recordatorios y enlaces de voucher desde el dominio verificado `@dmgotravell.lat` (DKIM/SPF/DMARC), y reporta eventos de entrega o rebote vía Webhooks Svix. | Resend. |
| **Amazon S3 (Multimedia)** | Servicio gestionado de objetos (privado, IAM). | Almacena de forma durable y privada las imágenes del catálogo turístico, hoteles y movilidad bajo el prefijo `media/*`, consumido exclusivamente por el backend mediante `S3MediaStorage` (`ADR-020`). | Amazon Web Services (AWS). |

> **Criterio de modelado C4:** Amazon S3 (Multimedia) aparece como dependencia externa de almacenamiento de objetos consumida vía AWS SDK/IAM, mientras que la aplicación web SPA, la API y la base de datos transaccional PostgreSQL 16 (Amazon RDS) forman parte interna de la caja **DMGOTRAVEL** y se descomponen en el [Nivel 2](Nivel2-DiagramadeContenedores.md). Los componentes perimetrales de red y CDN (Route 53, CloudFront, AWS WAF y ALB) se documentan en el Nivel 2 y en [arquitectura-de-despliegue.md](../02-arquitectura/arquitectura-de-despliegue.md).

---

## 5. Relaciones de contexto

| Origen | Destino | Descripción | Protocolo / Canal |
|---|---|---|---|
| **Cliente / Viajero** | **DMGOTRAVEL** | Consulta catálogo, hoteles y movilidad; se registra/autentica, reserva, paga, descarga vouchers PDF+QR y gestiona su perfil. | HTTPS (`https://dmgotravell.lat`) |
| **Administrador** | **DMGOTRAVEL** | Administra catálogo, inventario nocturno, movilidad, multimedia, reservas, reembolsos, reportes, exportaciones, auditoría e infraestructura. | HTTPS (`https://dmgotravell.lat/admin`) |
| **DMGOTRAVEL** | **Google Identity** | Inicia flujo OAuth 2.0 con PKCE e intercambia código de autorización para validar la identidad externa del viajero. | HTTPS / OAuth 2.0 & OIDC |
| **DMGOTRAVEL** | **Culqi** | Solicita cargos y reembolsos con montos calculados exclusivamente por el backend. | HTTPS / REST API (`api.culqi.com`) |
| **Culqi** | **DMGOTRAVEL** | Notifica resultados de pago al endpoint `/api/v1/webhooks/culqi` para validación de firma HMAC e idempotencia. | HTTPS / Webhook firmado |
| **DMGOTRAVEL** | **Resend** | Solicita envío de correos transaccionales desde `DM GO TRAVEL <notificaciones@dmgotravell.lat>`. | HTTPS / REST API (`api.resend.com`) |
| **Resend** | **DMGOTRAVEL** | Notifica eventos `email.delivered`, `email.bounced`, `email.complained` y `email.delivery_delayed` a `/api/v1/webhooks/resend`. | HTTPS / Webhook Svix firmado |
| **DMGOTRAVEL** | **Amazon S3 (Multimedia)** | Guarda, lee y elimina objetos multimedia validados (*magic bytes* `≤ 5 MB`) en bucket privado sin acceso público. | HTTPS / AWS SDK (`IAmazonS3` + Rol IAM) |

---

## 6. Decisiones arquitectónicas y estado de implementación (`Specs 001`–`016`)

| # | Decisión consolidada | Estado implementado en producción |
|---|---|---|
| 1 | **Autoridad financiera exclusiva en el backend (`RN-09`).** | DMGOTRAVEL calcula precios, impuestos y subtotales de tour + hotel y los congela en *snapshots* históricos (`ReservationOfferSnapshot`, `ReservationLodgingSnapshot`). |
| 2 | **Aislamiento PCI con Culqi (`RN-18`).** | El backend jamás recibe ni almacena PAN/CVV; opera con tokens de Culqi Checkout, valida firmas HMAC (`HmacWebhookSignatureVerifier`) y deduplica eventos en `ProcessedWebhookEvent`. |
| 3 | **Confirmación verificada por pago e idempotencia.** | Una reserva pasa de `Pending` a `Confirmed` únicamente tras evidencia de pago validada; incluye soporte administrativo de reembolsos (`RefundCase` + `CulqiHttpRefundGateway`). |
| 4 | **Identidad propia + federación Google OAuth 2.0.** | Tokens de acceso firmados con **RSA-2048 (`RS256`)** de corta duración (5 min) y rotación de `RefreshToken` en cookies `HttpOnly`, `Secure`, `SameSite=Lax` bajo dominio unificado *same-origin*. |
| 5 | **Notificaciones desacopladas con dominio verificado.** | Persistencia en *Transactional Outbox* (`NotificationDelivery`) despachada asíncronamente vía Resend con DKIM/SPF/DMARC sobre `dmgotravell.lat` y trazabilidad de incidentes vía Svix. |
| 6 | **Vouchers oficiales verificables sin sesión.** | Generación nativa `%PDF-1.4` (`VoucherPdfBuilder`) con código QR vectorial firmado mediante `HMAC-SHA256` verificable en `/api/v1/vouchers/verify` (`Spec 016`). |
| 7 | **Multimedia privada en Amazon S3 (`ADR-020`).** | Bucket `dmgotravel-prod-media-*` con *Block Public Access* total (`403` directo), validación de cabeceras binarias JPEG/PNG/WebP y entrega controlada en `/api/v1/media/{assetId}`. |
