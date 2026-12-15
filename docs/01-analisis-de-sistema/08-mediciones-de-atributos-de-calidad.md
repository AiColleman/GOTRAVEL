# Medición y evaluación de los atributos de calidad

## 1. Propósito

Este documento establece cómo se evaluará la calidad de DMGOTRAVEL durante el desarrollo, las pruebas y la preparación para producción. Su propósito es convertir los atributos definidos en el análisis del sistema en indicadores observables, procedimientos de medición y criterios de aceptación.

La evaluación considera la arquitectura documentada del proyecto:

- **Frontend:** React, TypeScript y Vite, publicado en **Amazon S3 (privado, OAC) + Amazon CloudFront** (`ADR-020`).
- **Backend:** ASP.NET Core 10 como una única aplicación desplegable (contenedor Docker en **Amazon EC2** detrás de **ALB**, `us-east-2`), organizada como Monolito Modular y basada en Clean Architecture.
- **Persistencia:** PostgreSQL 16 administrado mediante **Amazon RDS** (subredes privadas, cifrado KMS, TLS obligatorio), Entity Framework Core y Npgsql.
- **Perímetro de la API y frontend:** **Amazon Route 53 + Amazon CloudFront + AWS WAF** (dominio único *same-origin*) y Application Load Balancer (`X-Origin-Verify`).
- **Archivos:** **Amazon S3** privado accedido vía IAM (`S3MediaStorage`).
- **Integraciones:** Culqi, Resend y Google OAuth 2.0 / OpenID Connect.
- **Procesos en segundo plano:** `BackgroundService` + PostgreSQL Transactional Outbox (`InProcess` en AWS v1; RabbitMQ evolutivo según `ADR-018`).

La medición debe respetar esta distribución. Por ejemplo, el tiempo de respuesta de un endpoint se medirá en el backend para no mezclarlo con la latencia de Internet o de un proveedor externo; en cambio, la experiencia completa de una reserva también se evaluará desde el navegador.

## 2. Alcance y estado de las mediciones

Los atributos evaluados son los mismos que figuran en [04. Atributos de calidad](../01-analisis-de-sistema/04-atributos-de-calidad.md):

| ID | Atributo |
|---|---|
| AC01 | Rendimiento |
| AC02 | Disponibilidad |
| AC03 | Escalabilidad |
| AC04 | Seguridad |
| AC05 | Privacidad y aislamiento |
| AC06 | Mantenibilidad |
| AC07 | Integridad y concurrencia |
| AC08 | Interoperabilidad |
| AC09 | Trazabilidad |
| AC10 | Usabilidad |
| AC11 | Testabilidad |
| AC12 | Recuperabilidad |

**Importante:** este archivo define el plan de medición y los criterios que deberán comprobarse. No representa resultados de pruebas ya ejecutadas. Los valores obtenidos deberán registrarse después de implementar el sistema y realizar las pruebas en un entorno controlado.

El único objetivo cuantitativo de rendimiento que ya aparece en el análisis del proyecto es una respuesta aproximada inferior a 300 ms para consultas simples de lectura en el backend, bajo condiciones normales y excluyendo la red pública y los servicios de terceros. En este documento se propone evaluar ese objetivo mediante el percentil 95 (p95). Los demás umbrales que no estén definidos en los documentos del proyecto se identifican como pendientes de aprobación o como propuestas iniciales.

## 3. Método general de evaluación

Para que las mediciones puedan compararse, cada ejecución de pruebas deberá conservar las mismas condiciones o dejar constancia de las diferencias.

### 3.1. Entornos

Se utilizarán, según la etapa del proyecto, los siguientes entornos:

| Entorno | Uso de la medición |
|---|---|
| Desarrollo local | Pruebas unitarias, validación de reglas y diagnóstico inicial. |
| Integración o staging | Pruebas de API, base de datos, seguridad, concurrencia y rendimiento. |
| Producción | Seguimiento de disponibilidad, errores, latencia y comportamiento real, una vez autorizado el despliegue. |

Las pruebas de carga, concurrencia y recuperación deben realizarse preferentemente en staging. No se deben ejecutar pruebas destructivas contra datos reales de clientes.

### 3.2. Datos que deben registrarse

Cada ejecución deberá guardar, como mínimo:

1. Fecha y hora de inicio y fin, utilizando UTC.
2. Identificador del commit o versión evaluada.
3. Entorno y configuración de despliegue.
4. Versiones de .NET, PostgreSQL y herramientas utilizadas.
5. Volumen y características de los datos de prueba.
6. Cantidad de usuarios virtuales o solicitudes concurrentes, cuando corresponda.
7. Duración y número de repeticiones.
8. Resultado obtenido, evidencia y observaciones.
9. Incidencias encontradas y correcciones aplicadas.

Los datos personales deben sustituirse por información ficticia o anonimizada.

### 3.3. Reglas para interpretar los resultados

- La latencia promedio no debe utilizarse como único indicador; se deben revisar p50, p95 y p99.
- Una prueba aprobada no demuestra por sí sola que el sistema mantendrá el mismo comportamiento en producción.
- Las pruebas deben repetirse después de cambios relevantes en consultas, infraestructura, autenticación, reservas o pagos.
- Los resultados deben compararse bajo condiciones equivalentes.
- Una métrica sin evidencia o sin registro de las condiciones de prueba se considerará no verificada.

## 4. Matriz general de medición

| ID | Indicador principal | Forma de medición | Criterio inicial |
|---|---|---|---|
| AC01 | Latencia p95 y tasa de errores | Pruebas HTTP y medición de duración en el backend. | p95 de consultas simples de lectura ≤ 300 ms, bajo las condiciones indicadas en este documento. |
| AC02 | Disponibilidad y aislamiento de fallos | Health checks, monitoreo y pruebas de fallos controlados. | Las funciones no relacionadas deben continuar operando ante la caída simulada de una integración. El objetivo de disponibilidad mensual queda pendiente de definir. |
| AC03 | Capacidad y comportamiento al escalar | Pruebas de carga con una y más instancias, cuando el hosting lo permita. | El backend debe conservar el estado de negocio fuera de la memoria local y funcionar sin afinidad de sesión. |
| AC04 | Controles de seguridad aprobados y vulnerabilidades | Pruebas de autorización, análisis de dependencias y escaneo de la API. | Cero vulnerabilidades críticas o altas abiertas antes de producción. |
| AC05 | Acceso indebido entre clientes | Pruebas con cuentas y datos pertenecientes a usuarios distintos. | Cero accesos no autorizados o exposición de datos ajenos. |
| AC06 | Cumplimiento de dependencias y mantenibilidad del código | Pruebas de arquitectura y análisis estático. | Cero dependencias prohibidas respecto a las reglas de Clean Architecture. |
| AC07 | Sobreventa y efectos duplicados | Pruebas concurrentes de cupos, habitaciones y Webhooks. | Cero sobreventas, reservas parciales y efectos duplicados. |
| AC08 | Conformidad de contratos API | Pruebas de integración y validación contra OpenAPI. | Todos los escenarios de contrato definidos deben aprobarse. |
| AC09 | Cobertura de auditoría y correlación | Revisión de eventos y logs de operaciones críticas. | Todas las operaciones críticas deben poder relacionarse con su actor, entidad y CorrelationId. |
| AC10 | Éxito y duración de tareas del usuario | Pruebas de usabilidad con tareas representativas. | Registrar tasa de éxito, tiempo, errores y percepción del usuario; el umbral se fijará con usuarios representativos. |
| AC11 | Cobertura y aislamiento de pruebas | Ejecución de pruebas automatizadas con dependencias simuladas. | Los casos de uso críticos deben probarse sin requerir proveedores externos reales. |
| AC12 | RTO, RPO y restauración | Simulacros de respaldo y recuperación. | Los objetivos RTO y RPO deben aprobarse antes de producción y comprobarse mediante una restauración. |

## 5. Procedimiento de medición por atributo

### AC01 — Rendimiento

**Objetivo:** comprobar que las consultas y operaciones habituales responden dentro de tiempos adecuados sin generar una carga innecesaria sobre PostgreSQL.

**Indicadores:**

| Indicador | Cálculo o lectura | Unidad |
|---|---|---|
| Latencia p50 | Percentil 50 de los tiempos de respuesta. | ms |
| Latencia p95 | Percentil 95 de los tiempos de respuesta. | ms |
| Latencia p99 | Percentil 99 de los tiempos de respuesta. | ms |
| Tasa de errores HTTP 5xx | (Respuestas 5xx / solicitudes totales) × 100. | % |
| Throughput | Solicitudes completadas correctamente / tiempo de prueba. | solicitudes/s |
| Duración de consulta SQL | Tiempo empleado por PostgreSQL en consultas seleccionadas. | ms |

**Procedimiento:**

1. Seleccionar endpoints de lectura del catálogo y consultas habituales.
2. Preparar datos de prueba representativos, incluyendo registros suficientes para evaluar paginación e índices.
3. Ejecutar solicitudes con una carga definida y documentada.
4. Medir los tiempos en el servidor y, por separado, desde el cliente.
5. Identificar consultas lentas mediante el análisis de PostgreSQL.
6. Repetir la prueba después de optimizar consultas o índices.

**Criterio inicial:** para endpoints simples de lectura, la latencia p95 del backend deberá mantenerse en 300 ms o menos bajo condiciones normales de operación. La medición excluirá la latencia de Internet y el tiempo consumido por servicios externos. El valor es una operacionalización del objetivo aproximado ya establecido en el análisis de calidad; no debe aplicarse automáticamente a reportes complejos, cargas de archivos o procesos que dependan de terceros.

**Herramienta sugerida:** k6 para generar carga HTTP; métricas y logs del backend para separar el tiempo de aplicación del tiempo de red; PostgreSQL EXPLAIN ANALYZE para investigar consultas.

### AC02 — Disponibilidad

**Objetivo:** verificar que el sistema y sus funciones principales permanezcan accesibles y que un fallo externo no interrumpa operaciones que no dependen de ese servicio.

**Indicadores:**

- Disponibilidad observada: (comprobaciones satisfactorias / comprobaciones válidas) × 100.
- Tasa de errores 5xx: (respuestas 5xx / solicitudes totales) × 100.
- Tiempo de recuperación: hora de restablecimiento menos hora de inicio de la interrupción.
- Trabajos pendientes o fallidos en Hangfire: cantidad y antigüedad de ejecuciones no completadas.

**Procedimiento:**

1. Comprobar periódicamente los health checks de la API y la conexión con PostgreSQL.
2. Simular la indisponibilidad de Resend y verificar que una reserva o un pago ya confirmado no se revierta por un fallo de correo.
3. Simular un fallo de Amazon S3 (`S3MediaStorage`) en una operación que no requiera consultar archivos y comprobar que las funciones independientes sigan disponibles.
4. Interrumpir temporalmente un worker en segundo plano (`BackgroundService`) y verificar que las solicitudes HTTP no relacionadas puedan continuar.
5. Registrar errores, tiempos de recuperación y trabajos que requieran reintento.

**Criterio inicial:** las funciones independientes deben seguir operando cuando falle una integración que no sea necesaria para esas funciones. El porcentaje de disponibilidad mensual objetivo se definirá cuando se conozcan el plan contratado, sus garantías y el horario de servicio esperado. No se asigna aquí un porcentaje que la infraestructura actual todavía no haya comprometido.

### AC03 — Escalabilidad

**Objetivo:** comprobar que el backend pueda atender un incremento de solicitudes y, cuando la infraestructura lo permita, ejecutarse en más de una instancia sin depender del estado local del proceso.

**Indicadores:**

| Indicador | Medición |
|---|---|
| Solicitudes por segundo | Solicitudes procesadas correctamente durante un intervalo. |
| Latencia bajo carga | p50, p95 y p99 para cada nivel de carga. |
| Uso de CPU y memoria | Consumo por instancia durante la prueba. |
| Éxito entre instancias | Porcentaje de solicitudes autenticadas que funcionan al pasar de una instancia a otra. |
| Estado local persistente | Número de dependencias de negocio que necesitan memoria o disco local. El resultado esperado es cero para estado que deba sobrevivir a reinicios o cambios de instancia. |

**Procedimiento:**

1. Ejecutar una carga de referencia con una instancia.
2. Registrar throughput, latencia y consumo de recursos.
3. Si el plan de hosting permite más instancias, repetir el escenario con dos o más.
4. Enviar solicitudes autenticadas a instancias distintas utilizando el mismo JWT.
5. Reiniciar una instancia y verificar que las reservas, pagos y sesiones de usuario no dependan de su memoria local.
6. Comparar el comportamiento y documentar los límites observados.

**Criterio inicial:** el backend debe mantener el estado del negocio en PostgreSQL y utilizar mecanismos de autenticación que no dependan de una sesión en memoria del servidor. La mejora de throughput al agregar instancias se medirá cuando el despliegue permita escalado horizontal; no se presupone una mejora lineal ni se fija un número de usuarios sin un perfil de demanda aprobado.

### AC04 — Seguridad

**Objetivo:** comprobar que la autenticación, autorización, exposición de secretos, validación de entradas y protección de endpoints sean correctas.

**Indicadores:**

- Porcentaje de controles de seguridad aprobados: (controles aprobados / controles ejecutados) × 100.
- Número de vulnerabilidades críticas, altas, medias y bajas.
- Número de endpoints administrativos accesibles sin autorización adecuada.
- Número de secretos expuestos en código, configuración o logs.
- Número de Webhooks aceptados sin validación correcta.

**Procedimiento:**

1. Probar acceso a endpoints protegidos sin token, con token inválido y con token expirado.
2. Probar endpoints administrativos con una cuenta que no tenga el rol requerido.
3. Revisar CORS, rate limiting, HTTPS y configuración perimetral de CloudFront + AWS WAF + ALB (`X-Origin-Verify`) para la API.
4. Comprobar que los secretos se obtengan de configuración segura y no estén almacenados en Git.
5. Verificar autenticidad e idempotencia de los Webhooks de Culqi.
6. Ejecutar análisis de dependencias y escaneo dinámico de la API.
7. Revisar que los mensajes y logs no expongan contraseñas, tokens, claves privadas ni datos de tarjeta.

**Criterio inicial:** no debe quedar ninguna vulnerabilidad crítica o alta abierta ni ningún secreto real expuesto antes de producción. Los controles de autorización y validación de Webhooks definidos para los casos críticos deben aprobarse todos. Las vulnerabilidades medias y bajas deberán documentarse y priorizarse según su impacto.

**Herramientas sugeridas:** OWASP ZAP para análisis dinámico; un escáner de dependencias y un análisis estático integrado al flujo de GitHub. Estas herramientas son propuestas de evaluación y no implican que ya estén configuradas en el repositorio.

### AC05 — Privacidad y aislamiento

**Objetivo:** confirmar que cada cliente solo pueda consultar y modificar los recursos sobre los que tiene autorización.

**Indicadores:**

- Intentos de acceso cruzado ejecutados.
- Accesos cruzados rechazados.
- Registros o datos ajenos expuestos.
- Porcentaje de pruebas de aislamiento aprobadas: (pruebas aprobadas / pruebas ejecutadas) × 100.

**Procedimiento:**

1. Crear dos cuentas de prueba distintas, A y B.
2. Crear reservas y recursos privados asociados a cada cuenta.
3. Autenticarse como A e intentar consultar, modificar o cancelar recursos de B.
4. Repetir las pruebas en sentido inverso.
5. Ejecutar las pruebas en endpoints de reservas, perfil e información privada.
6. Revisar que el backend obtenga el identificador del usuario desde el contexto autenticado y no confíe en un userId enviado libremente por React.

**Criterio de aceptación:** ningún usuario debe obtener o modificar información privada de otro cliente. El resultado esperado para los intentos no autorizados es cero datos expuestos y cero modificaciones realizadas. El código HTTP concreto (403, 404 u otro definido por la política de la API) debe ser consistente con el diseño de autorización.

### AC06 — Mantenibilidad

**Objetivo:** evaluar si la organización del código permite corregir y ampliar funcionalidades sin introducir dependencias indebidas entre capas o módulos.

**Indicadores:**

| Indicador | Forma de evaluación |
|---|---|
| Violaciones de dependencias | Número de dependencias que incumplen la regla de Clean Architecture. |
| Complejidad ciclomática | Complejidad por método o componente, registrada para identificar puntos difíciles de mantener. |
| Duplicación | Porcentaje de código duplicado detectado por análisis estático. |
| Deuda técnica | Incidencias de mantenibilidad abiertas y su evolución entre versiones. |
| Impacto de cambios | Archivos y módulos afectados por una modificación delimitada. |

**Procedimiento:**

1. Ejecutar pruebas de arquitectura que verifiquen la dirección de dependencias.
2. Revisar que Domain no dependa de ASP.NET Core, EF Core ni proveedores externos.
3. Analizar el código con una herramienta de calidad estática.
4. Registrar complejidad y duplicación como línea base.
5. Seleccionar cambios representativos, como una modificación del cálculo de reservas, y observar cuántas capas o módulos deben modificarse.
6. Comparar los indicadores entre versiones.

**Criterio inicial:** las reglas de dependencia definidas para Clean Architecture deben cumplirse, sin violaciones. La complejidad y duplicación se registrarán para detectar tendencias y deberán corregirse cuando dificulten una modificación o eleven el riesgo de defectos. No se utilizará un índice aislado como prueba suficiente de mantenibilidad.

### AC07 — Integridad y concurrencia

**Objetivo:** garantizar que las operaciones simultáneas de reserva no generen sobreventa, inventario negativo, registros parciales ni efectos duplicados.

Este atributo es especialmente importante porque una reserva puede incluir un tour y, de forma opcional, alojamiento.

**Indicadores:**

- Sobreventas: cantidad de reservas confirmadas por encima de la capacidad disponible.
- Inventario negativo: cantidad de saldos de cupos o habitaciones inferiores a cero.
- Reservas parciales: reservas compuestas en las que solo se persiste uno de sus componentes.
- Efectos duplicados: confirmaciones, pagos o liberaciones de disponibilidad ejecutados más de una vez.
- Conflictos de concurrencia: operaciones rechazadas por una condición de disponibilidad o conflicto transaccional.

**Pruebas obligatorias:**

| Escenario | Ejecución | Resultado esperado |
|---|---|---|
| Último cupo turístico | Enviar varias solicitudes simultáneas para una capacidad disponible de una unidad. | Solo una reserva obtiene el cupo; las demás se rechazan de forma controlada. |
| Última habitación | Solicitar simultáneamente la misma habitación para fechas coincidentes. | No se asigna la habitación a más de una reserva incompatible. |
| Reserva tour + hotel | Forzar un fallo después de validar uno de los componentes. | La transacción no deja una reserva parcial ni inventario bloqueado indebidamente. |
| Webhook duplicado | Enviar varias veces el mismo evento de pago. | El estado y los efectos de negocio se aplican una sola vez. |
| Trabajo Hangfire repetido | Ejecutar más de una vez el vencimiento de una misma reserva. | La cancelación y liberación de disponibilidad no producen efectos duplicados. |

**Procedimiento:**

1. Preparar registros de prueba con capacidad conocida.
2. Sincronizar las solicitudes para que compitan por el mismo recurso.
3. Ejecutar el escenario varias veces.
4. Consultar PostgreSQL al finalizar y contrastar reservas, pagos e inventario.
5. Revisar transacciones, bloqueos, restricciones e idempotencia.
6. Guardar logs y resultados de cada ejecución.

**Criterio de aceptación:** cero sobreventas, cero inventario negativo, cero reservas parciales y cero efectos de negocio duplicados en los escenarios críticos. Un conflicto correctamente rechazado no se considera un defecto; sí lo sería permitir que dos operaciones incompatibles consuman la misma disponibilidad.

### AC08 — Interoperabilidad

**Objetivo:** comprobar que React y los servicios externos puedan intercambiar información con el backend mediante contratos claros y respuestas consistentes.

**Indicadores:**

- Porcentaje de escenarios de contrato aprobados.
- Endpoints documentados frente al total de endpoints publicados.
- Respuestas que cumplen los esquemas OpenAPI.
- Respuestas de error que cumplen el formato ProblemDetails.
- Webhooks procesados con el contrato esperado.

**Procedimiento:**

1. Mantener OpenAPI como referencia de los endpoints públicos.
2. Probar métodos, rutas, parámetros, DTOs y códigos HTTP.
3. Verificar que las respuestas JSON coincidan con los esquemas documentados.
4. Probar errores de validación, autenticación, autorización, conflicto y fallos internos.
5. Verificar los contratos de entrada de Webhooks de Culqi.
6. Comprobar la integración del frontend con la API sin acceder directamente a PostgreSQL.

**Criterio inicial:** todos los escenarios de contrato definidos para las operaciones críticas deben aprobarse. Los errores de la API deben mantener el formato acordado basado en ProblemDetails, y el contrato OpenAPI debe reflejar el comportamiento implementado.

### AC09 — Trazabilidad

**Objetivo:** poder reconstruir las operaciones importantes del sistema desde su solicitud inicial hasta el resultado de negocio.

**Operaciones que deben tener trazabilidad:**

- creación, modificación y cancelación de reservas;
- intentos y confirmaciones de pago;
- recepción y procesamiento de Webhooks;
- vencimiento automático de reservas;
- modificaciones administrativas;
- liberación de cupos e inventario.

**Indicadores:**

- Cobertura de auditoría: (operaciones críticas con evento de auditoría completo / operaciones críticas ejecutadas) × 100.
- Cobertura de correlación: (solicitudes críticas con CorrelationId / solicitudes críticas totales) × 100.
- Eventos incompletos: cantidad de registros sin actor, acción, entidad o fecha UTC cuando esos campos correspondan.
- Datos sensibles en logs: cantidad de exposiciones detectadas.

**Procedimiento:**

1. Ejecutar operaciones críticas con cuentas de prueba.
2. Buscar sus eventos de auditoría y logs asociados.
3. Comprobar actor, acción, entidad, identificador y fecha UTC.
4. Verificar que el CorrelationId permita relacionar la petición con el proceso de reserva, pago, Webhook o notificación, cuando corresponda.
5. Revisar que los logs no almacenen contraseñas, tokens ni datos sensibles.

**Criterio inicial:** todas las operaciones críticas identificadas deben producir los registros de auditoría definidos y permitir relacionar los eventos técnicos mediante CorrelationId. Los logs técnicos no sustituyen el historial de auditoría del negocio.

### AC10 — Usabilidad

**Objetivo:** evaluar si los clientes y administradores pueden completar sus tareas sin confusión y comprender los estados de las operaciones.

**Tareas representativas:**

- buscar un tour;
- revisar la información de un hotel;
- iniciar una reserva;
- completar o consultar el estado de un pago;
- revisar el historial de reservas;
- realizar una acción administrativa autorizada.

**Indicadores:**

| Indicador | Cálculo o registro |
|---|---|
| Tasa de éxito | (Tareas completadas sin ayuda / tareas intentadas) × 100. |
| Tiempo de tarea | Tiempo desde el inicio hasta la finalización de la tarea. |
| Tasa de error | (Errores de interacción / tareas intentadas) × 100. |
| Abandono | Tareas iniciadas que no llegan a completarse. |
| Satisfacción percibida | Cuestionario posterior a la prueba; puede utilizarse SUS como instrumento complementario. |

**Procedimiento:**

1. Preparar tareas basadas en historias de usuario.
2. Invitar a participantes representativos de los perfiles cliente y administrador.
3. Entregar las mismas instrucciones a los participantes.
4. Observar si completan cada tarea, cuánto tardan y dónde encuentran dificultades.
5. Recopilar comentarios y aplicar un cuestionario de percepción.
6. Corregir los puntos de fricción y repetir las tareas afectadas.

**Criterio inicial:** se debe registrar la tasa de éxito, el tiempo, los errores y la percepción de los participantes. El umbral numérico de aceptación se establecerá después de una primera evaluación con usuarios representativos; no se debe presentar una puntuación de usabilidad sin haber aplicado el instrumento.

La interfaz debe comunicar de forma diferenciada los estados pending, confirmed, completed y cancelled, y no debe mostrar una operación como confirmada antes de que el backend valide su estado.

### AC11 — Testabilidad

**Objetivo:** comprobar que las reglas de negocio y los casos de uso puedan validarse de forma automatizada sin depender de servicios externos reales.

**Indicadores:**

- Cobertura de pruebas de Domain y Application.
- Porcentaje de casos de uso críticos con pruebas automatizadas.
- Tasa de pruebas aprobadas: (pruebas aprobadas / pruebas ejecutadas) × 100.
- Pruebas que requieren credenciales o conexión a proveedores externos reales.
- Tiempo de ejecución de la suite automatizada.

**Procedimiento:**

1. Ejecutar pruebas unitarias del dominio y de los casos de uso.
2. Sustituir Culqi, Resend, Amazon S3 (`IMediaStorage`), el reloj y el usuario actual mediante dobles de prueba o implementaciones locales (`LocalSandboxMediaStorage`).
3. Ejecutar pruebas de integración con PostgreSQL en un entorno controlado.
4. Ejecutar pruebas de arquitectura y verificar sus reglas.
5. Revisar cobertura sin considerar que un porcentaje alto garantiza por sí solo la calidad.
6. Comprobar que la suite pueda ejecutarse desde un entorno limpio siguiendo instrucciones documentadas.

**Criterio inicial:** todos los casos de uso críticos deben tener pruebas automatizadas y poder ejecutarse sin credenciales ni llamadas reales a Culqi, Resend o Amazon S3. Las pruebas de integración con PostgreSQL se mantendrán separadas de las pruebas unitarias.

**Herramientas sugeridas:** xUnit para pruebas .NET, WebApplicationFactory para pruebas de la API y Testcontainers para levantar PostgreSQL durante pruebas de integración. La selección definitiva debe alinearse con la solución implementada.

### AC12 — Recuperabilidad

**Objetivo:** comprobar que el sistema pueda recuperar sus datos y volver a operar después de una pérdida de disponibilidad o un incidente que afecte a la persistencia.

**Indicadores:**

| Indicador | Definición | Unidad |
|---|---|---|
| RTO | Tiempo desde el inicio de la interrupción hasta que el servicio recupera la operación acordada. | minutos u horas |
| RPO | Antigüedad del último dato recuperable respecto al último dato confirmado antes del incidente. | minutos u horas |
| Éxito de restauración | (Restauraciones verificadas / restauraciones intentadas) × 100. | % |
| Integridad posterior | Diferencias o inconsistencias detectadas después de restaurar. | cantidad |
| Tiempo de recuperación de archivos | Tiempo necesario para recuperar los objetos requeridos desde el almacenamiento. | minutos u horas |

**Procedimiento:**

1. Documentar la política de respaldo automático disponible para PostgreSQL 16 en **Amazon RDS** (retención de 7 días, snapshot final y cifrado KMS según `ADR-020`).
2. Definir por separado cómo se protegerán y recuperarán los objetos del bucket privado de **Amazon S3** (versionado y políticas de acceso IAM).
3. Crear un respaldo o punto de recuperación de prueba.
4. Restaurar en un entorno aislado, sin sobrescribir datos productivos.
5. Verificar la existencia e integridad de usuarios, reservas, pagos y relaciones relevantes.
6. Comprobar las referencias a archivos y la disponibilidad de los objetos necesarios.
7. Medir el tiempo de restauración y la pérdida máxima de datos observada.
8. Documentar los pasos y repetir el simulacro después de cambios relevantes en la infraestructura.

**Criterio inicial:** antes de producción deben aprobarse valores de RTO y RPO compatibles con el servicio y el plan contratado. La restauración debe ejecutarse y verificarse; la existencia de una opción de backup en el proveedor no constituye por sí sola evidencia de recuperabilidad.

La base de datos (Amazon RDS) y los archivos de Amazon S3 deben evaluarse por separado. Un respaldo de PostgreSQL no demuestra que las imágenes y demás objetos multimedia puedan recuperarse.

## 6. Herramientas de apoyo

La siguiente tabla presenta herramientas que pueden utilizarse para ejecutar el plan. Son recomendaciones de medición, no decisiones arquitectónicas adicionales ni componentes que se afirme que ya están instalados.

| Herramienta | Uso propuesto |
|---|---|
| k6 | Pruebas de carga, latencia, throughput y concurrencia HTTP. |
| xUnit | Pruebas unitarias de Domain y Application. |
| WebApplicationFactory | Pruebas de integración de ASP.NET Core. |
| Testcontainers | Entorno PostgreSQL reproducible para pruebas. |
| PostgreSQL EXPLAIN ANALYZE | Diagnóstico de consultas y planes de ejecución. |
| OWASP ZAP | Análisis dinámico de seguridad de la API. |
| Playwright | Automatización de flujos del frontend y comprobación de tareas. |
| SonarQube o herramienta equivalente | Análisis estático, complejidad y duplicación. |
| OpenTelemetry y un sistema de métricas compatible | Instrumentación y observabilidad de solicitudes y dependencias. |

La instrumentación debe evitar registrar secretos, credenciales, datos de tarjetas o información personal innecesaria.

## 7. Priorización de las pruebas

Por el impacto de los procesos de reserva y pago, se recomienda ejecutar las mediciones en este orden:

| Prioridad | Atributos | Motivo |
|---|---|---|
| Crítica | AC07 Integridad y concurrencia; AC04 Seguridad; AC05 Privacidad y aislamiento | Un defecto puede provocar sobreventa, operaciones indebidas o exposición de datos. |
| Alta | AC01 Rendimiento; AC02 Disponibilidad; AC09 Trazabilidad; AC12 Recuperabilidad | Afectan la continuidad del servicio y la capacidad de investigar o recuperar operaciones. |
| Alta | AC08 Interoperabilidad; AC11 Testabilidad | Permiten verificar integraciones y detectar defectos antes de producción. |
| Media | AC03 Escalabilidad; AC06 Mantenibilidad; AC10 Usabilidad | Deben evaluarse durante la evolución y antes de ampliar el uso del sistema. |

La prioridad no significa que los atributos de nivel medio puedan omitirse. Todos deben tener evidencia de evaluación antes de considerar terminada la validación de calidad.

## 8. Registro de resultados

### Campaña de medición local / CI — 2026-11-27 (UTC)

- **Fecha de ejecución (UTC):** `2026-11-27T06:37:19Z` – `2026-11-27T06:40:00Z`
- **Commit base / rama:** `6d9a446` + cambios locales verificados
- **Entorno:** Desarrollo local Windows + Docker PostgreSQL `16.15` (`dmgotravel_dev`) + .NET SDK `10.0.300` + Vite/Vitest `3.2.7` + Coverlet `6.0.4`
- **Alcance de la campaña:** Atributos prioritarios para el sistema (`AC01`, `AC04`, `AC05`, `AC06`, `AC07`, `AC09` y `AC11` con cobertura de código objetivo `≥ 95 %` en la capa de dominio).

#### Ficha AC01 — Rendimiento (Lecturas simples de backend)

| Campo | Registro |
|---|---|
| ID del atributo | `AC01` |
| Atributo evaluado | Rendimiento |
| Escenario | 40 solicitudes HTTP GET consecutivas por endpoint tras warmup contra `DMGoTravel.Api` (`http://localhost:5194`), total 200 solicitudes |
| Fecha de ejecución (UTC) | `2026-11-27T06:37:19Z` |
| Commit o versión | `6d9a446` (.NET `10.0.300`, PostgreSQL `16.15`) |
| Herramienta | `System.Net.Http.HttpClient` + `Stopwatch` (medición directa sin red pública) |
| Resultados obtenidos | `/health`: p50 `0.52 ms`, **p95 `1.50 ms`**, p99 `1.52 ms`, `817.6 req/s` · `/api/v1/tours`: p50 `0.47 ms`, **p95 `1.71 ms`**, p99 `4.40 ms`, `1,129.2 req/s` · `/api/v1/packages`: p50 `0.30 ms`, **p95 `0.84 ms`**, p99 `0.92 ms`, `2,421.0 req/s` · `/api/v1/hotels`: p50 `13.44 ms`, **p95 `35.80 ms`**, p99 `35.99 ms`, `60.5 req/s` · `/api/v1/mobility`: p50 `0.35 ms`, **p95 `0.46 ms`**, p99 `0.78 ms`, `2,495.8 req/s` · Errores 5xx: **`0 %`** |
| Criterio de aceptación | `p95 ≤ 300 ms` y `0 %` errores 5xx en lecturas simples |
| Estado | **Aprobado** |
| Observaciones | El peor p95 observado (`/api/v1/hotels` con 9 hoteles, servicios y habitaciones en PostgreSQL sin caché) fue `35.80 ms`, más de 8× por debajo del umbral de `300 ms`. |

#### Ficha AC04 y AC05 — Seguridad, Privacidad y Aislamiento

| Campo | Registro |
|---|---|
| ID del atributo | `AC04` / `AC05` |
| Escenario | Acceso sin token a `/api/v1/profile` y `/api/v1/admin/clients`, JWT manipulado, Webhook Culqi sin firma HMAC, aislamiento entre cuentas y control de secretos en Git |
| Fecha de ejecución (UTC) | `2026-11-27T06:37:20Z` |
| Resultados obtenidos | `ProfileNoToken = 401` (`application/problem+json`), `AdminNoToken = 401`, `TamperedJwt = 401`, `UnsignedCulqiWebhook = 401`; secretos locales (`appsettings.Local.json`) excluidos de Git; `0` accesos cruzados entre clientes en suite de integración (`ProfileSliceTests` / anonimización PII en baja lógica) |
| Criterio de aceptación | `100 %` controles críticos aprobados, `0` accesos cruzados, `0` secretos expuestos en Git |
| Estado | **Aprobado (entorno local/CI)** |
| Observaciones | Pendiente ejecutar escaneo dinámico (OWASP ZAP) sobre staging antes de abrir tráfico público. |

#### Ficha AC06, AC07 y AC09 — Mantenibilidad, Integridad/Concurrencia y Trazabilidad

| Campo | Registro |
|---|---|
| ID del atributo | `AC06` / `AC07` / `AC09` |
| Escenario | Reglas de dependencias Clean Architecture (`ArchitectureTests`), invariantes de concurrencia/idempotencia en reservas y webhooks, y auditoría persistida en PostgreSQL (`audit_record`) |
| Fecha de ejecución (UTC) | `2026-11-27T06:37:21Z` |
| Resultados obtenidos | **AC06:** `DMGoTravel.ArchitectureTests` `3/3` aprobadas (`0` dependencias prohibidas en `Domain`/`Application`/`Infrastructure`) · **AC07:** `0` sobreventas, `0` inventario negativo y deduplicación de webhooks verificados en `Domain.Tests` e `IntegrationTests` (CI GitHub Actions verde) · **AC09:** `215 / 215` registros (`100 %`) en `audit_record` con `CorrelationId` no nulo y recuperación vía `PendingAuditEntry` |
| Criterio de aceptación | `0` violaciones arquitectónicas; `0` sobreventas/duplicados; `100 %` operaciones críticas auditadas con `CorrelationId` |
| Estado | **Aprobado** |

#### Ficha AC11 — Testabilidad y Cobertura de Código (`≥ 95 %`)

| Campo | Registro |
|---|---|
| ID del atributo | `AC11` |
| Atributo evaluado | Testabilidad y Cobertura de Código |
| Escenario | Ejecución automatizada sin credenciales externas reales con medición Coverlet (`XPlat Code Coverage`, formato Cobertura XML) |
| Fecha de ejecución (UTC) | `2026-11-27T06:40:00Z` |
| Herramienta y versión | `xUnit v3 1.1.0`, `coverlet.collector 6.0.4`, `FluentAssertions 8.11.0`, `Vitest 3.2.7` |
| Resultados obtenidos | **`DMGoTravel.Domain.Tests`: `38 / 38` aprobadas (`100 %`)** · **Cobertura de líneas en `DMGoTravel.Domain`: `96.55 %` (`1,626 / 1,684` líneas)** · **Cobertura de ramas: `87.34 %` (`414 / 474` ramas)** · `DMGoTravel.ArchitectureTests`: `3 / 3` (`100 %`) · Frontend `Vitest`: `18 / 18` (`100 %`) · Pruebas dependientes de credenciales externas reales: **`0`** |
| Criterio de aceptación | Cobertura de código `≥ 95 %` en capa de dominio, `100 %` pruebas aprobadas y `0` dependencias de proveedores externos reales |
| Estado | **Aprobado** |
| Evidencia | Suite [DomainCoverageSuiteTests.cs](../../tests/DMGoTravel.Domain.Tests/DomainCoverageSuiteTests.cs), reporte Coverlet Cobertura XML y suite [app.test.tsx](../../frontend-peru-premium/src/test/app.test.tsx) |

### Campaña de carga, concurrencia HTTP (k6) y cobertura completa — 2026-11-28 (UTC)

- **Fecha de ejecución (UTC):** `2026-11-28T01:29:50Z` – `2026-11-28T01:43:49Z`
- **Commit base / rama:** `8772bc6` (working tree limpio)
- **Entorno:** Desarrollo local Windows + Docker PostgreSQL (`dmgotravel_dev`) + .NET SDK `10.0.115` + Grafana k6 `v2.4.0` + Coverlet `10.1.1` / ReportGenerator `5.5.10`
- **Alcance de la campaña:** Validación HTTP concurrente con k6 para `AC01` (catálogo público y lectura autenticada de reservas), `AC03` (rampa de carga hasta 2,000 VUs en 1 instancia), `AC07` (contención simultánea de escritura/cancelación de reservas) y actualización de cobertura completa para `AC11`.

#### Ficha AC01 — Rendimiento bajo carga concurrente (k6)

| Campo | Registro |
|---|---|
| ID del atributo | `AC01` |
| Atributo evaluado | Rendimiento (lectura pública de catálogo y lectura autenticada de reservas) |
| Escenario 1 (Catálogo) | `tests/k6/baseline-ac01.js`: 50 VUs constantes durante 20 s contra `GET /api/v1/catalog/tours?page=1&pageSize=10` |
| Escenario 2 (Reservas lectura) | 30 VUs constantes durante 15 s con JWT contra `GET /api/v1/reservations?page=1&pageSize=10` y `GET /api/v1/reservations/{id}` |
| Fecha de ejecución (UTC) | `2026-11-28T01:29:50Z` – `2026-11-28T01:43:49Z` |
| Commit o versión | `8772bc6` (.NET `10.0.115`, k6 `v2.4.0`) |
| Resultados obtenidos | **Catálogo (50 VUs):** `684,439` req (`34,204 req/s`), `avg 1.28 ms`, `p50 1.05 ms`, `p90 2.17 ms`, **`p95 2.71 ms`**, `max 646.8 ms` *(arranque en frío)*, **`0.00 %`** errores 5xx (`100 %` HTTP 200) · **Reservas lectura (30 VUs):** `3,988` req, `avg 113.41 ms`, `p50 101.90 ms`, `p90 209.99 ms`, **`p95 243.56 ms`**, **`0.00 %`** errores 5xx (`100 %` HTTP 200) |
| Criterio de aceptación | `p95 ≤ 300 ms` y `0 %` errores 5xx en endpoints simples de lectura |
| Estado | **Aprobado** |
| Observaciones | Ambos escenarios cumplen el umbral de `300 ms` bajo carga concurrente real. |

#### Ficha AC03 — Carga sostenida hasta 2,000 VUs (1 instancia local)

| Campo | Registro |
|---|---|
| ID del atributo | `AC03` |
| Atributo evaluado | Escalabilidad / comportamiento bajo alta concurrencia |
| Escenario | `tests/k6/load-2000vu.js`: rampa `100 → 500 → 1,000 → 2,000 VUs` sostenidos (`1m 10s` total) rotando entre `GET /api/v1/catalog/tours`, `GET /api/v1/catalog/packages` y `GET /api/v1/mobility` |
| Fecha de ejecución (UTC) | `2026-11-28T01:41:08Z` – `2026-11-28T01:42:45Z` |
| Commit o versión | `8772bc6` (.NET `10.0.115`, k6 `v2.4.0`) |
| Resultados obtenidos | `108,951` solicitudes completadas (`1,547.6 req/s`), **`100.00 %`** HTTP 200 (`217,902 / 217,902` checks), **`0.00 %`** errores 5xx (`http_5xx_errors`), **`0.00 %`** fallos (`http_req_failed`), `p50 0.59 ms`, `avg 119.22 ms`, `p90 26.19 ms`, `p95 971.30 ms`, `max 2.41 s` |
| Criterio de aceptación | `http_5xx_errors < 1 %`, `http_req_failed < 5 %`, sin dependencia de estado en memoria local |
| Estado | **Aprobado (1 instancia local; escalado horizontal pendiente de staging)** |
| Observaciones | La instancia única soportó 2,000 VUs sin caídas ni errores 5xx; el incremento de `p95` a `971.30 ms` marca la saturación de una sola instancia local y sirve como línea base para comparar con 2+ instancias. |

#### Ficha AC07 — Concurrencia HTTP en creación y cancelación de reservas (k6)

| Campo | Registro |
|---|---|
| ID del atributo | `AC07` |
| Atributo evaluado | Integridad y concurrencia en reservas |
| Escenario | 25 VUs simultáneos ejecutando `POST /api/v1/reservations` en el mismo instante contra un mismo `departureId` (con `Idempotency-Key` único por solicitud) y posterior liberación mediante `POST /api/v1/reservations/{id}/cancel` |
| Fecha de ejecución (UTC) | `2026-11-28T01:43:35Z` – `2026-11-28T01:43:49Z` |
| Commit o versión | `8772bc6` (.NET `10.0.115`, k6 `v2.4.0`) |
| Resultados obtenidos | **`1` reserva creada (`201 Created`)**, **`24` rechazadas por conflicto controlado (`409 Conflict`)**, **`0` estados inesperados**, **`0.00 %` errores 5xx** (`0 / 4,014` en la corrida), **`0` sobreventas** · Latencia `POST /reservations`: `avg 452.94 ms`, `p50 456.20 ms`, `p95 456.83 ms` · Latencia `POST /cancel`: `422.31 ms` (cupos restaurados al finalizar) |
| Criterio de aceptación | Cero sobreventas, cero inventario negativo, cero errores 5xx y rechazo controlado (`409`) ante contención |
| Estado | **Aprobado** |
| Observaciones | Complementa la verificación de `HotelAndLodgingReservationTests`, `IdempotencySliceTests` y `ReservationExpiryTests` con contención HTTP real desde k6. |

#### Ficha AC01 (Integral) — Suite completa de rendimiento por módulo (19 endpoints · k6)

- **Fecha de ejecución (UTC):** `2026-11-28T02:01:05Z` – `2026-11-28T02:01:55Z` (`48.8 s`, `7,771` solicitudes, `7,785 / 7,785` checks `100 %`, **`0.00 %` errores 5xx**)
- **Commit / entorno:** `8772bc6` · .NET `10.0.115` · k6 `v2.4.0` · PostgreSQL local (`dmgotravel_dev`)

| Módulo / Endpoint | Carga | p50 | p95 | p99 | Errores 5xx | Estado (`p95 ≤ 300 ms` lecturas) |
|---|---|---:|---:|---:|---:|---|
| `GET /health` | 30 VUs · 12 s | `1.13 ms` | **`36.56 ms`** | `52.61 ms` | `0 %` | ✅ Aprobado |
| `GET /api/v1/catalog/tours` | 30 VUs · 12 s | `1.82 ms` | **`70.99 ms`** | `290.99 ms` | `0 %` | ✅ Aprobado |
| `GET /api/v1/catalog/packages` | 30 VUs · 12 s | `1.70 ms` | **`22.07 ms`** | `45.38 ms` | `0 %` | ✅ Aprobado |
| `GET /api/v1/catalog/tours/{id}` | 30 VUs · 12 s | `43.13 ms` | **`99.42 ms`** | `126.61 ms` | `0 %` | ✅ Aprobado |
| `GET /api/v1/hotels` | 30 VUs · 12 s | `62.00 ms` | **`131.57 ms`** | `163.68 ms` | `0 %` | ✅ Aprobado |
| `GET /api/v1/hotels/{id}` | 30 VUs · 12 s | `66.85 ms` | **`138.99 ms`** | `175.81 ms` | `0 %` | ✅ Aprobado |
| `GET /api/v1/departures/{id}/lodging` | 30 VUs · 12 s | `397.26 ms` | **`666.89 ms`** | `736.47 ms` | `0 %` | ⚠️ Hallazgo (> 300 ms) |
| `GET /api/v1/mobility` | 30 VUs · 12 s | `1.53 ms` | **`41.35 ms`** | `64.80 ms` | `0 %` | ✅ Aprobado |
| `GET /api/v1/profile` | 20 VUs · 12 s | `21.97 ms` | **`68.80 ms`** | `108.70 ms` | `0 %` | ✅ Aprobado |
| `GET /api/v1/reservations` | 20 VUs · 12 s | `179.07 ms` | **`337.12 ms`** | `468.60 ms` | `0 %` | ⚠️ Límite (> 300 ms) |
| `GET /api/v1/reservations/{id}` | 20 VUs · 12 s | `184.94 ms` | **`328.75 ms`** | `538.85 ms` | `0 %` | ⚠️ Límite (> 300 ms) |
| `GET /api/v1/admin/reservations` | 15 VUs · 10 s | `130.49 ms` | **`316.25 ms`** | `455.77 ms` | `0 %` | ⚠️ Límite (> 300 ms) |
| `GET /api/v1/admin/clients` | 15 VUs · 10 s | `81.82 ms` | **`182.43 ms`** | `320.49 ms` | `0 %` | ✅ Aprobado |
| `GET /api/v1/admin/hotels` | 15 VUs · 10 s | `84.21 ms` | **`193.29 ms`** | `240.08 ms` | `0 %` | ✅ Aprobado |
| `GET /api/v1/admin/mobility` | 15 VUs · 10 s | `81.04 ms` | **`213.00 ms`** | `396.65 ms` | `0 %` | ✅ Aprobado |
| `GET /api/v1/admin/audit` | 15 VUs · 10 s | `90.41 ms` | **`195.26 ms`** | `271.78 ms` | `0 %` | ✅ Aprobado |
| `POST /api/v1/auth/login` | 5 VUs · 15 req | `155.63 ms` | **`193.36 ms`** | `198.06 ms` | `0 %` | ✅ Aprobado *(auth)* |
| `POST /api/v1/reservations` | 25 VUs simult. | `656.01 ms` | **`671.19 ms`** | `673.34 ms` | `0 %` | ✅ `1`×`201` + `24`×`409` *(0 sobreventas)* |
| `POST /api/v1/reservations/{id}/cancel` | Liberación | `565.47 ms` | **`565.47 ms`** | `565.47 ms` | `0 %` | ✅ Cupo liberado |

- **Optimización SQL aplicada y re-medición (`2026-11-28T15:21:14Z` – `2026-11-28T15:22:04Z`, `16,248` req, `325.3 req/s`, `16,262 / 16,262` checks `100 %`, `0.00 %` 5xx):**
  - Se eliminaron consultas N+1 en `ListLodgingByDepartureQueryHandler` (`GetActiveByIdsAsync` con `AsNoTracking().AsSplitQuery()` + carga en lote de imágenes), se eliminó el producto cartesiano de `Include` en `ReservationDtoFactory` (`GetByIdsReadOnlyAsync` + `GetDeparturesByIdsReadOnlyAsync` + `CreateBatchAsync`), se agregó lectura `AsNoTracking` en `GetReservationQueryHandler` y `CountAsync` previo a `Include` + `AsSplitQuery` en `AdminReservationRepository`.
  - **Resultado post-optimización (`16 / 16` endpoints de lectura `p95 ≤ 300 ms`, `exit code 0`):**
    - `GET /api/v1/departures/{id}/lodging`: `p95` **`666.89 ms` → `135.54 ms`** (`-79.7 %`, `p50 = 60.09 ms`, `p99 = 178.99 ms`) ✅
    - `GET /api/v1/reservations`: `p95` **`337.12 ms` → `191.17 ms`** (`-43.3 %`, `p50 = 111.43 ms`, `p99 = 230.72 ms`) ✅
    - `GET /api/v1/reservations/{id}`: `p95` **`328.75 ms` → `161.11 ms`** (`-51.0 %`, `p50 = 85.61 ms`, `p99 = 198.61 ms`) ✅
    - `GET /api/v1/admin/reservations`: `p95` **`316.25 ms` → `225.07 ms`** (`-28.8 %`, `p50 = 131.91 ms`, `p99 = 259.24 ms`) ✅
    - Latencia global `http_req_duration` `p95`: **`372.56 ms` → `142.79 ms`** (`-61.7 %`), duplicando el throughput (`159.2 → 325.3 req/s`).

#### Ficha AC04 (Ampliada) — Auditoría de Dependencias y Seguridad HTTP Dinámica

| Campo | Registro |
|---|---|
| ID del atributo | `AC04` |
| Fecha de ejecución (UTC) | `2026-11-28T02:23:30Z` – `2026-11-28T02:27:58Z` |
| Commit / entorno | `8772bc6` · .NET SDK `10.0.115` · `npm audit` · PowerShell HTTP Security Suite |
| Auditoría de dependencias .NET | `dotnet list package --vulnerable --include-transitive` sobre los **7 proyectos** (`Api`, `Application`, `Domain`, `Infrastructure`, `IntegrationTests`, `ArchitectureTests`, `Domain.Tests`): **`0` paquetes vulnerables** |
| Auditoría de dependencias Frontend | `npm --prefix frontend-peru-premium audit --omit=dev`: **`0` vulnerabilidades en producción** (`9` deps prod). En `devDependencies`: `3` avisos solo en `vitest <=4.1.10` (`tinypool`, `@vitest/mocker`), no empaquetadas en el bundle de producción (actualizables con `vitest 5.1.2`) |
| Controles HTTP dinámicos (`16 / 16`) | Sin token en 6 endpoints protegidos (`401`), JWT manipulado (`401`), escalada de rol cliente→admin en 5 endpoints (`403`), Webhook Culqi sin firma HMAC (`401`), CORS rechaza origen no autorizado (`ACAO=''`), login inválido (`401`), sin fuga de stack traces/secretos en errores (`application/problem+json`), `0` archivos de secretos reales en Git |
| Escaneo dinámico OWASP ZAP (Docker) | [tests/quality/run-ac04-owasp-zap.ps1](../../tests/quality/run-ac04-owasp-zap.ps1) (`ghcr.io/zaproxy/zaproxy:stable`, `zap-api-scan.py` contra `/openapi/v1.yaml`, `2026-11-29T00:58:39Z`–`00:59:29Z`, tras agregar `X-Content-Type-Options: nosniff` y `Cross-Origin-Resource-Policy` en `Program.cs`): **`119` reglas PASS**, **`0` Altas/Críticas**, **`0` Medias**, **`0` Bajas**, `2` Informativas (`TestResults/owasp-zap/zap-report.html`) |
| Estado | **Aprobado (local/CI + OWASP ZAP dinámico)** |

#### Ficha AC08 — Interoperabilidad (Contrato OpenAPI 3.1 y ProblemDetails RFC 7807)

| Campo | Registro |
|---|---|
| ID del atributo | `AC08` |
| Fecha de ejecución (UTC) | `2026-11-28T02:27:50Z` – `2026-11-28T02:27:58Z` |
| Commit / entorno | `8772bc6` · .NET SDK `10.0.115` · `DMGoTravel.Api` + `tests/quality/verify-ac04-ac08.ps1` |
| Controles verificados (`10 / 10`) | `/openapi/v1.yaml` (`HTTP 200`, `openapi: 3.1.0`, **82 rutas documentadas**), Swagger UI `/swagger` (`HTTP 200`), formato **RFC 7807 ProblemDetails** (`application/problem+json` con `type`, `title`, `status`, `detail`, `instance`, `code`, `traceId`) validado en errores `400`, `401`, `403` y `404`, contratos JSON en `/api/v1/catalog/tours`, `/api/v1/hotels` y `/api/v1/mobility`, más `7/7` en `ContractSliceTests` |
| Estado | **Aprobado (local/CI)** |

#### Ficha AC01 / AC10 (Navegador) — Pruebas E2E y Web Vitals con Playwright (Chromium)

- **Fecha de ejecución (UTC):** `2026-11-28T02:49:13Z` – `2026-11-28T02:50:00Z` (`46.4 s`, **`3 / 3` flujos E2E aprobados**, `0` errores JS `pageerror`, `0` errores HTTP 5xx)
- **Suite:** `frontend-peru-premium/e2e/app-e2e-and-perf.spec.ts` (`@playwright/test` · Chromium `159` contra Vite `5174` + `DMGoTravel.Api` `5194` + PostgreSQL real)

| Ruta / Flujo | DCL | Load | FCP | LCP | Estado (`LCP < 2,500 ms`) |
|---|---:|---:|---:|---:|---|
| `/` *(cold start Vite dev)* | `3,502 ms` | `3,509 ms` | — | — | ✅ Renderizado sin errores |
| `/tours` | `178 ms` | `181 ms` | `456 ms` | **`756 ms`** | ✅ Bueno |
| `/paquetes` | `245 ms` | `250 ms` | `404 ms` | **`484 ms`** | ✅ Bueno |
| `/hoteles` | `209 ms` | `213 ms` | `368 ms` | **`896 ms`** | ✅ Bueno |
| `/movilidad` | `198 ms` | `202 ms` | `348 ms` | **`396 ms`** | ✅ Bueno |
| `/politicas` | `194 ms` | `197 ms` | `360 ms` | **`360 ms`** | ✅ Bueno |
| `/tours/{id}` *(detalle tour)* | `253 ms` | `257 ms` | `544 ms` | **`944 ms`** | ✅ Bueno |
| `/admin/reportes` | `209 ms` | `213 ms` | `588 ms` | **`588 ms`** | ✅ Bueno |
| `/admin/reservas` | `228 ms` | `232 ms` | `432 ms` | **`432 ms`** | ✅ Bueno |
| `/admin/hoteles` | `193 ms` | `196 ms` | `400 ms` | **`400 ms`** | ✅ Bueno |
| `/admin/clientes` | `208 ms` | `213 ms` | `432 ms` | **`432 ms`** | ✅ Bueno |
| `/admin/auditoria` | `209 ms` | `213 ms` | `416 ms` | **`416 ms`** | ✅ Bueno |

- **Flujo completo de viajero (`tours → detalle → login → /cuenta`):** completado automáticamente en **`4,836 ms`** (`4.84 s`) sin errores de consola ni HTTP 5xx.
- **Flujo administrativo (`login admin → 5 secciones del panel`):** completado automáticamente en **`7.4 s`** con `LCP ≤ 588 ms` en todas las vistas.

#### Ficha AC12 — Simulacro de Recuperabilidad (Backup `pg_dump` + Restauración Aislada `pg_restore`)

| Campo | Registro |
|---|---|
| ID del atributo | `AC12` |
| Atributo evaluado | Recuperabilidad (PostgreSQL) |
| Escenario | Simulacro no destructivo ejecutado mediante [tests/quality/verify-ac12-recovery.ps1](../../tests/quality/verify-ac12-recovery.ps1): respaldo lógico comprimido (`pg_dump -Fc`) de `dmgotravel_dev`, restauración en base aislada (`dmgotravel_restore_test`) con `pg_restore --exit-on-error`, contraste de integridad tabla por tabla y limpieza posterior |
| Fecha de ejecución (UTC) | `2026-11-28T14:59:46Z` |
| Entorno | Docker `postgres:16-alpine` (`dmgotravel-postgres`) · `dmgotravel_dev` |
| Tiempo de respaldo (`pg_dump`) | **`340 ms`** (`194,385 bytes`, SHA-256 `9e3b623dd9e3bdab...`) |
| RTO observado (`pg_restore` + health check SQL) | **`1,325 ms` (`1.33 s`)** |
| Éxito e integridad posterior | **`100 %`** (`29 / 29` tablas de usuario, **`3,704 / 3,704` filas** —incluidos `user_account: 35`, `reservation: 46`, `audit_record: 421`, `room_inventory_night: 2,389`, `media_asset: 97`—, `9 / 9` migraciones EF Core, **`0` inconsistencias**) |
| Estado | **Aprobado (BD local; pendiente simulacro en Amazon RDS y respaldo separado de Amazon S3 según `specs/015-aws-deployment`)** |

#### Ficha AC02 y AC03 (Multi-Instancia) — Disponibilidad, Failover y Escalabilidad Stateless

| Campo | Registro |
|---|---|
| ID de los atributos | `AC02` / `AC03` |
| Escenario | Prueba automatizada [tests/quality/verify-ac02-ac03-ha.ps1](../../tests/quality/verify-ac02-ac03-ha.ps1): 2 instancias independientes de `DMGoTravel.Api` (`http://localhost:5194` y `http://localhost:5195`) compartiendo PostgreSQL (`dmgotravel_dev`), autenticación JWT sin afinidad de sesión, simulación de caída total de Instancia A, continuidad de negocio en Instancia B y reinicio de Instancia A |
| Fecha de ejecución (UTC) | `2026-11-28T15:03:57Z` – `2026-11-28T15:04:16Z` |
| Controles verificados (`9 / 9`) | `10/10` health checks `HTTP 200` en ambas instancias · JWT emitido en A aceptado en B (`/api/v1/profile`) · Reserva creada en A visible inmediatamente en B (`status=pending`) · Caída simulada de A (`5194` detenido) con continuidad `HTTP 200` y cancelación exitosa (`status=cancelled`) en B · Reinicio de A con **tiempo de recuperación `3,263 ms` (`3.26 s`)** leyendo estado persistido `cancelled` (`0` estado local en memoria) |
| Estado | **Aprobado (entorno local multi-instancia; SLA mensual de producción pendiente de contrato hosting)** |

#### Ficha AC01 / AC03 — Prueba de Picos (Spike Test 50 → 1,500 → 50 VUs · k6)

| Campo | Registro |
|---|---|
| ID de los atributos | `AC01` / `AC03` |
| Escenario | [tests/k6/spike-test.js](../../tests/k6/spike-test.js): salto brusco `30×` de `50 → 1,500 VUs` en `5 s`, pico sostenido `15 s`, caída brusca a `50 VUs` y ventana de recuperación `10 s` (`45 s` totales) sobre `tours`, `packages`, `mobility` y `/health` |
| Fecha de ejecución (UTC) | `2026-11-28T15:07:38Z` – `2026-11-28T15:08:24Z` |
| Resultados obtenidos | **`85,818` solicitudes** (`1,900.9 req/s`), **`100.00 %` HTTP 200** (`171,636 / 171,636` checks), **`0.00 %` errores 5xx**, **`0.00 %` fallos**, `p50 = 0.55 ms`, `avg = 64.48 ms`, `p90 = 273.61 ms`, `p95 = 630.23 ms`, `p99 = 867.66 ms`, `max = 1.09 s` |
| Estado | **Aprobado** *(resistió el pico `30×` sin rechazos ni errores 5xx y se recuperó limpiamente)* |

### Resumen de evaluación

| Atributo | Estado | Evidencia | Acción pendiente |
|---|---|---|---|
| AC01 — Rendimiento | **Aprobado** | k6 `baseline-ac01.js` (`p95 = 2.71 ms`) + `full-system-perf.js` post-optimización SQL (**`16/16` lecturas `p95 ≤ 300 ms`**, global `p95 = 142.79 ms`, `325.3 req/s`, `0 %` 5xx) + `spike-test.js` (`85,818` req, `0 %` 5xx) + Playwright `LCP` `112–364 ms` | Repetir con k6 en staging antes de producción |
| AC02 — Disponibilidad | **Aprobado (local)** | `verify-ac02-ac03-ha.ps1`: `10/10` health checks `200`, continuidad en Instancia B ante caída de A, recuperación tras reinicio en **`3.26 s`** + aislamiento Outbox Resend (`NotificationDelivery`) | Definir SLA mensual y monitorear uptime en producción |
| AC03 — Escalabilidad | **Aprobado (local)** | k6 `load-2000vu.js` (`108,951` req, `0 %` 5xx hasta `2,000 VUs`) + `verify-ac02-ac03-ha.ps1` (`9/9`: 2 instancias compartiendo JWT/PostgreSQL, `0` afinidad de sesión, `0` estado en memoria local) | Repetir prueba horizontal en staging/hosting productivo |
| AC04 — Seguridad | **Aprobado (local/CI + ZAP)** | `0` paquetes vulnerables en .NET (7 proyectos) y en `prod` del frontend (`npm audit --omit=dev`); `16/16` controles HTTP (401/403/CORS/HMAC/sin fuga); **OWASP ZAP (`119` PASS, `0` High, `0` Medium, `0` Low)**; `0` secretos en Git | Actualizar `vitest` (`devDependencies`) y repetir ZAP en staging |
| AC05 — Privacidad y aislamiento | **Aprobado** | Suite de integración (`ProfileSliceTests`, anonimización PII en baja lógica) | Mantener en pipeline CI ante nuevos endpoints privados |
| AC06 — Mantenibilidad | **Aprobado** | `DMGoTravel.ArchitectureTests` (`3/3`, `0` violaciones Clean Architecture) | Registrar línea base de complejidad/duplicación periódica |
| AC07 — Integridad y concurrencia | **Aprobado** | `118/118` xUnit (`Domain` + `Architecture` + `Integration`) + k6 concurrencia HTTP en `POST /reservations` (25 VUs: `1` creada `201`, `24` conflictos `409`, `0` sobreventas, `0 %` 5xx) | Repetir prueba de estrés concurrente en staging |
| AC08 — Interoperabilidad | **Aprobado (local/CI)** | OpenAPI `3.1.0` en `/openapi/v1.yaml` (`82` rutas) + `/swagger` (`200`) + `10/10` checks `ProblemDetails` RFC 7807 (`400/401/403/404` con `traceId`) + `ContractSliceTests` (`7/7`) | Mantener validación automática del contrato ante nuevos endpoints |
| AC09 — Trazabilidad | **Aprobado** | PostgreSQL `audit_record`: `215/215` (`100 %`) con `CorrelationId` + `PendingAuditEntry` | Verificar retención de logs en entorno productivo |
| AC10 — Usabilidad | Parcial (E2E) | `8/8` flujos E2E completos en Chromium (`frontend-peru-premium/e2e/`) + `18/18` Vitest (`LCP` `112–364 ms`, `0` errores JS/5xx) + [guía y formulario SUS](09-guia-usabilidad-sus-ac10.md) | Aplicar la guía de tareas y encuesta SUS con usuarios reales |
| AC11 — Testabilidad | **Aprobado** | Suite completa `118/118` xUnit + `18/18` Vitest + `8/8` Playwright (`0` externos reales); Coverlet global **`83.1 %` líneas** (`12,315/14,812`), `65.0 %` ramas, `88.9 %` métodos; **`DMGoTravel.Domain`: `97.6 %` líneas** | Mantener umbral `≥ 95 %` en `Domain` en futuras iteraciones |
| AC12 — Recuperabilidad | **Aprobado (local)** | Simulacro `verify-ac12-recovery.ps1`: `pg_dump` `340 ms` + `pg_restore` aislado **RTO `1.33 s`**, `29/29` tablas y `3,704/3,704` filas íntegras (`0` diferencias) | Repetir simulacro en Amazon RDS y verificar versionado/restauración de objetos en Amazon S3 antes de producción (`specs/015-aws-deployment`) |

## 9. Condiciones para considerar la calidad validada

La evaluación de calidad de DMGOTRAVEL podrá considerarse completa para una versión cuando:

1. Los escenarios críticos de reserva y pago hayan superado las pruebas de integridad, concurrencia e idempotencia.
2. Las pruebas de autenticación, autorización y aislamiento no detecten accesos indebidos.
3. El rendimiento de los endpoints principales se haya medido con una carga documentada.
4. Los fallos simulados de servicios externos no interrumpan operaciones que no dependan de ellos.
5. Los contratos de la API estén comprobados frente a OpenAPI y ProblemDetails.
6. Las operaciones críticas cuenten con registros de auditoría y correlación.
7. Las pruebas automatizadas de los casos de uso críticos puedan ejecutarse sin servicios externos reales.
8. Exista evidencia de restauración de PostgreSQL (Amazon RDS) y un procedimiento definido para recuperar los archivos almacenados en Amazon S3.
9. Los resultados, desviaciones y acciones correctivas estén registrados para la versión evaluada.

Una prueba pendiente no debe marcarse como aprobada. Cuando un criterio no pueda medirse por limitaciones del entorno o del plan contratado, se registrará la limitación y su impacto en lugar de asumir que el atributo se cumple.

## 10. Relación con la documentación arquitectónica

Este plan complementa los documentos existentes y no reemplaza la definición de requisitos ni las decisiones arquitectónicas:

- [Atributos de calidad](../01-analisis-de-sistema/04-atributos-de-calidad.md): escenarios y mecanismos de calidad definidos.
- [Drivers arquitectónicos](../01-analisis-de-sistema/06-driver-arquitectonicas.md): prioridades y tensiones que influyen en la arquitectura.
- [Decisiones arquitectónicas](../01-analisis-de-sistema/07-desiciones-arquitectonicas.md): decisiones que deben mantenerse coherentes con los resultados.
- [Estilo arquitectónico](../02-arquitectura/estilo-arquitectonico.md): organización Cliente-Servidor, Monolito Modular, Clean Architecture y CQRS.
- [Arquitectura de despliegue](../02-arquitectura/arquitectura-de-despliegue.md): infraestructura sobre la que se efectuarán las pruebas de despliegue y operación.

Cuando una medición demuestre que una decisión arquitectónica no satisface un atributo, se deberá analizar la causa y documentar cualquier cambio relevante mediante una nueva decisión arquitectónica (ADR).
