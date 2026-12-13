# DMGOTRAVEL — Spec Kit Feature Index

Este directorio contiene la estructura nativa de **GitHub Spec Kit (`specify` v0.11.8)** sincronizada 1:1 con los requisitos del sistema (`docs/01-analisis-de-sistema/`), las especificaciones aprobadas (`sdd/`), y el sistema actualmente implementado (`src/`, `tests/`, `frontend-peru-premium/`).

- **Constitución del proyecto**: [`.specify/memory/constitution.md`](../.specify/memory/constitution.md) (`v1.2.0`)
- **Feature activa actual**: configurada en [`.specify/feature.json`](../.specify/feature.json) (`specs/015-aws-deployment`)
- **Próximo número automático** para `/speckit-specify`: `016-...`

## Índice de Funcionalidades (`001`–`016`)

| Nº | Carpeta Spec Kit | Requisitos (`RF`) | Historias (`HU`) | Estado | Artefactos Spec Kit |
|---|---|---|---|---|---|
| 001 | [`001-reservas`](001-reservas/) | RF05, RF06, RF10, RF11, RF18, RF19, RF22 | HU-06, HU-07, HU-10, HU-11, HU-22 | Implemented | `spec`, `plan`, `tasks`, `research`, `data-model`, `quickstart`, `contracts/`, `checklists/` |
| 002 | [`002-pagos`](002-pagos/) | RF07, RF08 | HU-08 | Implemented | `spec`, `plan`, `tasks`, `research`, `data-model`, `quickstart`, `contracts/`, `checklists/` |
| 003 | [`003-vencimiento`](003-vencimiento/) | RF21, RF22 | HU-20 | Implemented | `spec`, `plan`, `tasks`, `research`, `data-model`, `quickstart`, `contracts/`, `checklists/` |
| 004 | [`004-notificaciones`](004-notificaciones/) | RF09 (+ `004-C`) | HU-09 | Implemented | `spec`, `plan`, `tasks`, `research`, `data-model`, `quickstart`, `contracts/`, `checklists/` |
| 005 | [`005-identidad`](005-identidad/) | RF03, RF04 (+ `005-C`) | HU-03, HU-04, HU-05 | Implemented | `spec`, `plan`, `tasks`, `research`, `data-model`, `quickstart`, `contracts/`, `checklists/` |
| 006 | [`006-catalogo`](006-catalogo/) | RF01, RF02, RF13 | HU-01, HU-02, HU-14, HU-15 | Implemented | `spec`, `plan`, `tasks`, `research`, `data-model`, `quickstart`, `contracts/`, `checklists/` |
| 007 | [`007-hoteles`](007-hoteles/) | RF17, RF20 | HU-21, HU-23 (`HU-22` ref.) | Implemented | `spec`, `plan`, `tasks`, `research`, `data-model`, `quickstart`, `contracts/`, `checklists/` |
| 008 | [`008-perfil`](008-perfil/) | RF12 | HU-12, HU-13 | Implemented | `spec`, `plan`, `tasks`, `research`, `data-model`, `quickstart`, `contracts/`, `checklists/` |
| 009 | [`009-administracion-reservas`](009-administracion-reservas/) | RF14 | HU-16, HU-17 | Implemented | `spec`, `plan`, `tasks`, `research`, `data-model`, `quickstart`, `contracts/`, `checklists/` |
| 010 | [`010-clientes-auditoria`](010-clientes-auditoria/) | RF15, RF23 | HU-18 (+ auditoría HU-14/15/20) | Implemented | `spec`, `plan`, `tasks`, `research`, `data-model`, `quickstart`, `contracts/`, `checklists/` |
| 011 | [`011-reportes`](011-reportes/) | RF16 | HU-19 | Implemented | `spec`, `plan`, `tasks`, `research`, `data-model`, `quickstart`, `contracts/`, `checklists/` |
| 012 | [`012-multimedia`](012-multimedia/) | RF24 | HU-02, HU-14, HU-15, HU-21, HU-23 | Implemented | `spec`, `plan`, `tasks`, `research`, `data-model`, `quickstart`, `contracts/`, `checklists/` |
| 013 | [`013-movilidad-informativa`](013-movilidad-informativa/) | Ampliación `DEC-038`–`DEC-052` | Sin HU oficial nueva | Implemented | `spec`, `plan`, `tasks`, `research`, `data-model`, `quickstart`, `contracts/`, `checklists/` |
| 014 | [`014-rabbitmq-redis-infra`](014-rabbitmq-redis-infra/) | Evolución infra `ADR-018` / `ADR-019` (`AC01`, `AC02`, `AC03`, `RP06`) | Evolución transversal (preserva `001`–`013`) | Implemented | `spec`, `plan`, `tasks`, `research`, `data-model`, `quickstart`, `contracts/`, `checklists/` |
| 015 | [`015-aws-deployment`](015-aws-deployment/) | Despliegue AWS `ADR-020` (`AC01`, `AC02`, `AC04`, `AC05`, `AC09`, `AC11`, `RS02`) | Evolución transversal (preserva `001`–`014`) | Ready for Implementation | `spec`, `plan`, `tasks`, `research`, `data-model`, `quickstart`, `contracts/`, `checklists/` |
| 016 | [`016-observability-vouchers-trending`](016-observability-vouchers-trending/) | Observabilidad Admin, Rate Limiting + Trending `ZSET` y Voucher QR + Recordatorio 10m | Evolución transversal sobre Redis 7 y RabbitMQ 4 | In Implementation | `spec`, `plan`, `tasks` |

## Cobertura Completa `HU-01`–`HU-23` y `RF01`–`RF24`

- **Historias de usuario**: 23/23 (`HU-01`–`HU-23`) mapeadas con sus prioridades originales (`P1`–`P3`) y escenarios **Given / When / Then**.
- **Requisitos funcionales**: 24/24 (`RF01`–`RF24`) + ampliación aprobada de Movilidad (`013`) + complementos `004-C` y `005-C`.
- **Reglas de negocio**: 30/30 (`RN-01`–`RN-30`) y decisiones `DEC-001`–`DEC-241` reflejadas en la constitución y cada `spec.md`.

## Cómo operar con Spec Kit sobre cualquier funcionalidad

1. **Cambiar la feature activa** (para ejecutar `/speckit-analyze`, `/speckit-converge`, `/speckit-checklist`, etc.):
   - Editar `.specify/feature.json` con `"feature_directory": "specs/NNN-nombre"`, o
   - Definir temporalmente `$env:SPECIFY_FEATURE_DIRECTORY = "specs/NNN-nombre"` en PowerShell.
2. **Validar prerrequisitos de la feature activa**:
   ```powershell
   .\.specify\scripts\powershell\check-prerequisites.ps1 -RequireTasks -IncludeTasks
   ```
3. **Crear una nueva funcionalidad futura** (continuará automáticamente en `016-...`):
   - Invocar `/speckit-specify <descripción de la nueva funcionalidad>`.
4. **Actualizar contexto del agente**:
   ```powershell
   .\.specify\extensions\agent-context\scripts\powershell\update-agent-context.ps1 specs/015-aws-deployment/plan.md
   ```
