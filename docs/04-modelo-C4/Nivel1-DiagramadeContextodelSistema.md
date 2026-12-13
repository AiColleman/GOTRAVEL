# Nivel 1 · Diagrama de contexto del sistema

## 1. Objetivo

Mostrar **DMGOTRAVEL como una sola caja**: quiénes utilizan la plataforma de servicios turísticos y con qué sistemas externos se comunica. Esta vista presenta el alcance general del sistema sin descomponer su implementación.


---

## 2. Diagrama

![Diagrama de contexto de DMGOTRAVEL](../../img/nivel1-contexto-dmgotravel.jpeg)

Las flechas indican el sentido de las interacciones descritas; no representan una secuencia temporal ni el recorrido de cada petición. Las personas se muestran en azul oscuro, el sistema en alcance en azul y los sistemas externos en gris.

---

## 3. Personas (usuarios)

| Persona | Descripción | Qué hace en el sistema |
|---|---|---|
| **Cliente** | Usuario final que explora el catálogo público y contrata servicios turísticos (al registrarse o autenticarse con rol `client`). | Consulta sin autenticarse ofertas turísticas activas, detalles, itinerarios, imágenes, alojamientos y disponibilidad; se registra o inicia sesión con credenciales locales o Google; crea reservas de tour con alojamiento opcional, realiza pagos, consulta sus reservas y cancela las propias pendientes. Actualiza sus datos autorizados y solicita la baja lógica de su cuenta. |
| **Administrador** | Usuario autorizado con rol `admin`, responsable de la operación de DMGOTRAVEL. | Gestiona ofertas, hoteles, tipos de habitación, tarifas, inventario y multimedia; consulta clientes y todas las reservas, aplica transiciones válidas y revisa auditoría, indicadores y reportes. |

El actor **Cliente** engloba tanto la etapa de exploración pública del catálogo (previa al inicio de sesión) como las operaciones autenticadas de reserva, pago y autogestión de cuenta. No se incorporan vendedores, hoteleros con portal propio ni operadores de ERP como actores, porque esos accesos no están definidos en los requisitos actuales. La administración de hoteles se realiza dentro de DMGOTRAVEL por el administrador.

---

## 4. Sistemas

| Sistema | Tipo | Responsabilidad | Quién lo construye |
|---|---|---|---|
| **DMGOTRAVEL** | Sistema en alcance. | Permite consultar y administrar ofertas turísticas y alojamiento, gestionar cuentas, disponibilidad, reservas y pagos, enviar confirmaciones y obtener reportes y auditoría. | El equipo del proyecto. |
| **Culqi** | Sistema externo de pagos. | Procesa operaciones de pago y proporciona resultados y eventos que DMGOTRAVEL debe validar antes de confirmar una reserva. | Proveedor Culqi. |
| **Resend** | Sistema externo de correo. | Recibe solicitudes de envío y gestiona el envío de correos transaccionales de confirmación al cliente. | Proveedor Resend. |
| **Google** | Sistema externo de identidad. | Permite autenticar al usuario mediante su identidad de Google; DMGOTRAVEL valida el resultado y administra la cuenta y sus tokens propios. | Google. |
| **Amazon S3 (Multimedia)** | Servicio de almacenamiento de objetos (privado, IAM). | Almacena objetos multimedia del catálogo, incluidos los asociados a ofertas y hoteles, y permite su gestión y recuperación (`ADR-020`). | Amazon Web Services (AWS). |

Amazon S3 se representa por la integración de almacenamiento de objetos que consume DMGOTRAVEL (mediante `S3MediaStorage`), no como base de datos del negocio. La persistencia propia, la aplicación web, las tareas programadas y los módulos forman parte de la caja DMGOTRAVEL y se detallan en otros niveles. El hosting, DNS y protección perimetral corresponden a vistas de contenedores o despliegue; no se convierten en actores del negocio en este diagrama.

---

## 5. Relaciones

| Origen | Destino | Descripción | Protocolo |
|---|---|---|---|
| Cliente | DMGOTRAVEL | Consulta ofertas y alojamientos públicos, detalles y disponibilidad; se registra, se autentica, reserva, inicia pagos, consulta sus reservas y gestiona su cuenta. | — |
| Administrador | DMGOTRAVEL | Administra oferta e inventario, gestiona reservas y consulta clientes, auditoría y reportes. | — |
| DMGOTRAVEL | Culqi | Solicita procesar pagos y consulta resultados cuando corresponde al flujo definido. | HTTPS / API del proveedor. |
| Culqi | DMGOTRAVEL | Notifica eventos de pago para validación y procesamiento idempotente. | HTTPS / Webhooks. |
| DMGOTRAVEL | Resend | Solicita enviar al cliente la confirmación o comprobante después de validar el pago. | HTTPS / API del proveedor. |
| DMGOTRAVEL | Google | Solicita autenticación externa y valida la información de identidad devuelta. | HTTPS / OAuth 2.0 y OpenID Connect. |
| DMGOTRAVEL | Amazon S3 (Multimedia) | Almacena, recupera y gestiona archivos multimedia del catálogo (acceso privado mediante IAM). | HTTPS / AWS SDK (S3). |

> En el nivel 1 no se indica el protocolo entre personas y sistema: eso se detalla en el nivel 2. Los protocolos de integración son una descripción general; los contratos y mecanismos concretos deben detallarse en los documentos técnicos correspondientes.

La relación con Google resume el flujo de autenticación; no descompone redirecciones del navegador ni intercambios de tokens. La relación con Resend resume la solicitud de entrega al cliente; el diagrama no modela su buzón o proveedor de correo. Culqi se muestra con dos relaciones porque las notificaciones asíncronas son una interacción distinta de las solicitudes de pago.

---

## 6. Decisiones y supuestos

| # | Decisión o supuesto | Motivo |
|---|---|---|
| 1 | DMGOTRAVEL se representa como un único sistema. | El nivel 1 explica el contexto; no separa frontend, backend, módulos ni tareas internas. |
| 2 | Se distinguen únicamente cliente y administrador (unificando la navegación pública en el cliente). | Aunque el catálogo es público y las reservas/perfiles requieren identidad (`client`), la consulta previa forma parte del flujo natural del mismo cliente, mientras que las operaciones de negocio requieren rol `admin`. |
| 3 | La autenticación local pertenece a DMGOTRAVEL; Google es una alternativa externa. | El sistema administra credenciales locales y emite sus propios tokens después de autenticar al usuario. No utiliza Google como base de datos de usuarios del negocio. |
| 4 | Culqi procesa pagos; DMGOTRAVEL no almacena datos sensibles de tarjetas. | Respeta RN-18 y separa la gestión del servicio turístico del procesamiento de tarjetas. |
| 5 | Una reserva se confirma únicamente tras validar un pago exitoso. | Los eventos de Culqi se procesan de manera idempotente; un cambio administrativo manual no sustituye la evidencia del pago. |
| 6 | Resend es el canal de correo definido para las confirmaciones. | RF09 ya establece este proveedor; no se deja el canal de notificación como una decisión pendiente ni se añaden SMS o WhatsApp. |
| 7 | Amazon S3 es el almacenamiento de objetos para multimedia (`ADR-020`). | RF24 define el almacenamiento externo de archivos en bucket privado. Las reservas, pagos y datos del negocio permanecen bajo responsabilidad de DMGOTRAVEL. |
| 8 | Los hoteles se administran en DMGOTRAVEL, sin una integración externa de reservas hoteleras definida. | No se presume una API de hoteles, un ERP, un courier ni un portal de vendedores que el proyecto no contempla. |
| 9 | Los sistemas externos no se modifican como parte del proyecto. | DMGOTRAVEL se integra mediante sus contratos y adapta las respuestas a sus reglas internas. |
| 10 | La figura describe el diseño objetivo documentado. | No certifica que las integraciones estén desplegadas ni que existan contratos productivos configurados. |

### Pendientes por definir

| Tema | Detalle |
|---|---|
| Integración detallada de Culqi | Precisar el flujo de pago, operaciones utilizadas, validación de autenticidad de eventos, conciliación de resultados desconocidos y tratamiento de pagos tardíos o duplicados. |
| Cancelaciones posteriores al pago | Definir la política administrativa de cancelación y devolución; no habilitar una devolución automática por asumirla en este diagrama. |
| Identidad y sesiones | Especificar expiración, rotación y revocación de tokens, vinculación de cuentas Google, recuperación de contraseña y verificación de correo. |
| Comprobante y correo | Definir contenido, formato y política de reintentos. El uso de Resend ya está decidido; no se presupone un comprobante tributario electrónico. |
| Gestión de multimedia | Detallar acceso público o firmado, límites y validaciones de carga, conservación y limpieza de archivos sin referencia. |

---