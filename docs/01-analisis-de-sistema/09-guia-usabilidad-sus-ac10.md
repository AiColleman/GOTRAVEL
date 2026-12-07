# Guía de Evaluación de Usabilidad y Cuestionario SUS (AC10)

## 1. Propósito

Este documento proporciona el protocolo estandarizado para ejecutar la evaluación de **AC10 — Usabilidad** de **DMGOTRAVEL** con participantes reales (perfiles **Viajero/Cliente** y **Administrador**), complementando los 8 flujos E2E automatizados en Chromium (`frontend-peru-premium/e2e/`).

## 2. Condiciones de la sesión

- **Participantes recomendados:** 5 participantes representativos (al menos 3 en perfil Cliente y 2 en perfil Administrador).
- **Entorno:** Frontend `frontend-peru-premium` conectado a `DMGoTravel.Api` y PostgreSQL con datos ficticios de prueba (sin usar datos reales de clientes).
- **Reglas del moderador:**
  1. Entregar exactamente las mismas instrucciones a cada participante.
  2. No guiar ni anticipar clics; intervenir solo si el participante se bloquea por completo (registrar como *con ayuda* o *abandono*).
  3. Medir el tiempo desde que el participante termina de leer la consigna hasta completar la tarea.
  4. Verificar que el participante distinga sin confusión los estados `pending`, `confirmed`, `completed` y `cancelled`.

---

## 3. Tareas representativas (según AC10)

| ID | Perfil | Consigna para el participante | Criterio de éxito |
|---|---|---|---|
| **T1** | Cliente | Busca un tour turístico disponible, revisa su itinerario y selecciona una fecha de salida. | Abre `/tours/{id}` y selecciona una salida con cupos visibles sin ayuda. |
| **T2** | Cliente | Consulta los hoteles aliados disponibles y revisa los tipos de habitación y tarifas de uno de ellos. | Abre `/hoteles/{id}` e identifica habitaciones y precios en Soles (PEN). |
| **T3** | Cliente | Inicia sesión con tu cuenta de prueba y genera una reserva para 1 viajero hasta llegar a la pantalla de pago. | Aterriza en `/checkout/{id}` con el resumen y total en PEN. |
| **T4** | Cliente | En la pantalla de checkout, identifica el estado actual de tu reserva y el tiempo disponible para completar el pago. | Reconoce el estado `pending` y la ventana de retención de 15 minutos. |
| **T5** | Cliente | Regresa a tu historial de reservas, identifica el estado de tu reserva y cancélala. | Navega a `/cuenta`, cancela la reserva y confirma el cambio visual a `cancelled`. |
| **T6** | Admin | Inicia sesión como administrador, revisa el listado de reservas y consulta el registro de auditoría reciente. | Accede a `/admin/reservas` y `/admin/auditoria` sin confusión en la navegación. |

---

## 4. Plantilla de registro de observación por participante

Replicar esta tabla para cada participante (`P1`, `P2`, ..., `P5`):

- **Código de participante:** `P__` *(anónimo)* · **Perfil:** `Cliente / Admin` · **Fecha (UTC):** `YYYY-MM-DD`

| Tarea | Completada sin ayuda (Sí/No) | Tiempo (s) | Errores de interacción | Abandono (Sí/No) | Observaciones / puntos de fricción |
|---|---|---:|---:|---|---|
| T1 — Buscar tour | | | | | |
| T2 — Revisar hotel | | | | | |
| T3 — Iniciar reserva | | | | | |
| T4 — Estado de pago | | | | | |
| T5 — Historial y cancelación | | | | | |
| T6 — Acción administrativa | | | | | |

### Indicadores consolidados de la sesión

- **Tasa de éxito:** `(Tareas completadas sin ayuda / Tareas intentadas) × 100 = ____ %`
- **Tasa de error:** `(Errores de interacción / Tareas intentadas) × 100 = ____ %`
- **Tasa de abandono:** `(Tareas abandonadas / Tareas intentadas) × 100 = ____ %`
- **Tiempo promedio por tarea:** `____ s`

---

## 5. Cuestionario SUS (*System Usability Scale*)

Al finalizar las tareas, cada participante responde del **1 (Totalmente en desacuerdo)** al **5 (Totalmente de acuerdo)**:

| # | Afirmación | 1 | 2 | 3 | 4 | 5 |
|---|---|:-:|:-:|:-:|:-:|:-:|
| 1 | Creo que me gustaría utilizar este sistema con frecuencia. | ☐ | ☐ | ☐ | ☐ | ☐ |
| 2 | Encontré el sistema innecesariamente complejo. | ☐ | ☐ | ☐ | ☐ | ☐ |
| 3 | Pensé que el sistema era fácil de usar. | ☐ | ☐ | ☐ | ☐ | ☐ |
| 4 | Creo que necesitaría el apoyo de una persona técnica para poder utilizar este sistema. | ☐ | ☐ | ☐ | ☐ | ☐ |
| 5 | Encontré que las diversas funciones de este sistema estaban bien integradas. | ☐ | ☐ | ☐ | ☐ | ☐ |
| 6 | Pensé que había demasiada inconsistencia en este sistema. | ☐ | ☐ | ☐ | ☐ | ☐ |
| 7 | Imagino que la mayoría de las personas aprenderían a usar este sistema muy rápidamente. | ☐ | ☐ | ☐ | ☐ | ☐ |
| 8 | Encontré el sistema muy engorroso de utilizar. | ☐ | ☐ | ☐ | ☐ | ☐ |
| 9 | Me sentí muy seguro/a utilizando el sistema. | ☐ | ☐ | ☐ | ☐ | ☐ |
| 10 | Necesité aprender muchas cosas antes de poder empezar a utilizar este sistema. | ☐ | ☐ | ☐ | ☐ | ☐ |

### Cálculo e interpretación del puntaje SUS

1. Para ítems **impares** (`1, 3, 5, 7, 9`): restar `1` al valor marcado (`X = respuesta - 1`).
2. Para ítems **pares** (`2, 4, 6, 8, 10`): restar el valor marcado a `5` (`Y = 5 - respuesta`).
3. Sumar todos los valores y multiplicar por `2.5`:

$$\text{SUS} = \left(\sum X_{\text{impares}} + \sum Y_{\text{pares}}\right) \times 2.5$$

| Rango SUS | Interpretación de referencia |
|---|---|
| `≥ 80.3` | Excelente (grado A) |
| `68.0 – 80.2` | Bueno / aceptable por encima del promedio estándar (grado B–C) |
| `51.0 – 67.9` | Mejorable; priorizar corrección de fricciones observadas |
| `< 51.0` | Deficiente; requiere rediseño de los flujos críticos |

---

## 6. Registro final de resultados de la muestra

*(Completar únicamente después de aplicar las pruebas con participantes reales).*

| Participante | Perfil | Tasa de éxito (%) | Tiempo total (s) | Puntaje SUS | Principales comentarios |
|---|---|---:|---:|---:|---|
| P1 | | | | | |
| P2 | | | | | |
| P3 | | | | | |
| P4 | | | | | |
| P5 | | | | | |
| **Promedio** | — | **—** | **—** | **—** | — |
