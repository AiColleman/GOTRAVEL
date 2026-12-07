# Feature Specification: Identidad, Autenticación JWT RS256, Verificación y Google OAuth

**Feature Branch**: `005-identidad`

**Created**: 2026-10-31

**Status**: Implemented

**Input**: Requisitos de sistema `RF03`, `RF04`, historias de usuario `HU-03`, `HU-04`, `HU-05`, reglas `RN-25`–`RN-27`, decisiones `DEC-142`–`DEC-148`, `DEC-205`–`DEC-209` (origen documental: `docs/01-analisis-de-sistema/`, `sdd/specs/005-identidad/spec.md` v0.1 y `complemento-reemision-verificacion.md` `005-C` v0.1).

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Registro local de cliente y verificación de correo con reemisión (Priority: P1)

Como visitante (`HU-03`, `005-C`), quiero registrarme con correo y contraseña para crear mi cuenta `client`, recibir mi enlace único de verificación (y poder solicitar su reemisión si vence o no llegó), y quedar habilitado para reservar y pagar una vez verificado mi correo.

**Why this priority**: Es la puerta de entrada de clientes a todas las operaciones privadas del negocio.

**Independent Test**: Registrar una cuenta válida, comprobar creación con rol `client`, contraseña hasheada, rechazo al intentar reservar antes de verificar, reemisión de verificación invalidando enlaces previos y habilitación tras confirmar el enlace vigente.

**Acceptance Scenarios**:

1. **Given** un visitante que envía nombre, correo único y contraseña válida (≥ 8 caracteres y distinta del correo), **When** se registra, **Then** el sistema crea una cuenta activa con rol `client`, almacena el hash seguro (nunca en claro), emite access token y refresh token, y encola un correo de verificación de un solo uso.
2. **Given** un cliente registrado con correo aún sin verificar, **When** inicia sesión puede acceder a su cuenta, **Then** cualquier intento de crear una reserva o iniciar un pago es rechazado hasta completar la verificación del correo.
3. **Given** un cliente sin verificar que solicita reemitir la verificación (`005-C`), **When** solicita el reenvío, **Then** el sistema genera un nuevo enlace de un solo uso invalidando el enlace anterior (sin resucitar enlaces viejos) y confirma el correo idempotente al consumir el más reciente.

---

### User Story 2 - Inicio de sesión, rotación de refresh tokens y cierre de sesión seguro (Priority: P1)

Como cliente o administrador (`HU-04`), quiero iniciar sesión de forma segura mediante tokens JWT de corta duración y refresh tokens rotatorios, y cerrar sesión revocando únicamente la sesión actual.

**Why this priority**: Asegura acceso stateless a la API (`AC03`) y protege contra robo o reúso de credenciales (`AC04`).

**Independent Test**: Iniciar sesión con credenciales válidas, renovar con refresh token comprobando rotación, reutilizar el refresh rotado verificando revocación completa de la familia, y ejecutar logout revocando solo la sesión actual.

**Acceptance Scenarios**:

1. **Given** un usuario activo con credenciales válidas, **When** inicia sesión, **Then** el sistema emite un access token JWT firmado (corta duración) y un refresh token persistido por familia; ante credenciales inválidas devuelve un mensaje genérico sin revelar si el correo existe.
2. **Given** un refresh token válido, **When** se renueva la sesión, **Then** el sistema rota el token invalidando el anterior; si un token ya rotado vuelve a utilizarse, revoca toda la familia de refresh tokens exigiendo un nuevo inicio de sesión.
3. **Given** un usuario autenticado en múltiples dispositivos, **When** cierra sesión en uno de ellos, **Then** el sistema revoca únicamente el refresh token de la sesión actual manteniendo vigentes las demás sesiones.

---

### User Story 3 - Recuperación de contraseña segura (Priority: P1)

Como cliente (`DEC-144`), quiero solicitar la recuperación de mi contraseña mediante un enlace único por correo y restablecerla revocando todas mis sesiones previas.

**Why this priority**: Permite recuperación autónoma sin comprometer cuentas existentes ni enumerar correos registrados.

**Independent Test**: Solicitar recuperación (respuesta genérica para correos existentes o inexistentes), consumir el token de restablecimiento una vez comprobando cambio de hash y revocación de todas las sesiones, y verificar rechazo al reusar el mismo enlace.

**Acceptance Scenarios**:

1. **Given** cualquier correo enviado al flujo de recuperación, **When** se solicita el restablecimiento, **Then** el sistema responde genéricamente sin revelar existencia de la cuenta y, si existe y está activa, envía un enlace único de vigencia limitada.
2. **Given** un enlace válido de restablecimiento y una nueva contraseña válida, **When** se confirma el cambio, **Then** el sistema actualiza el hash, invalida el enlace y revoca todas las sesiones activas incrementando la versión de seguridad; reutilizar el enlace falla sin modificar la contraseña.

---

### User Story 4 - Acceso y vinculación con Google OAuth 2.0 / OpenID Connect (Priority: P2)

Como cliente (`HU-05`, `DEC-146`), quiero iniciar sesión con mi cuenta de Google (o vincular Google desde mi cuenta autenticada con contraseña) sin duplicar cuentas por correo.

**Why this priority**: Reduce fricción de acceso manteniendo estrictas garantías anti-toma de cuentas (`account takeover`).

**Independent Test**: Ejecutar inicio OAuth PKCE (`S256`) y callback con correo nuevo verificado (crea cuenta `client`), con correo existente de contraseña local (exige login local y vinculación posterior) y ejecutar vinculación autenticada verificando coincidencia de correo.

**Acceptance Scenarios**:

1. **Given** un visitante cuyo correo verificado de Google no tiene cuenta local, **When** completa el flujo Google OAuth 2.0 / OIDC con PKCE, **Then** el sistema crea una cuenta `client` verificada y emite tokens propios de DMGOTRAVEL.
2. **Given** un correo de Google que ya corresponde a una cuenta con contraseña local no vinculada, **When** intenta entrar directamente con Google, **Then** el sistema rechaza el acceso directo e indica iniciar con contraseña y vincular Google desde la cuenta autenticada.
3. **Given** un cliente autenticado que solicita vincular Google, **When** el correo verificado de Google coincide con su cuenta y no pertenece a otra, **Then** queda vinculada la identidad; si Google no verifica el correo o difiere, la vinculación se rechaza.

---

### User Story 5 - Control de roles RBAC y protección de cuentas administrativas (Priority: P1)

Como sistema de seguridad (`RN-26`, `RN-27`, `RS03`, `RS04`, `DEC-145`), debo reconocer únicamente los roles `client` y `admin`, impedir el registro público de administradores y restringir todo endpoint administrativo al rol `admin`.

**Why this priority**: Previene escalamiento de privilegios y accesos no autorizados a gestión de catálogo, reservas, clientes y auditoría.

**Independent Test**: Intentar registrarse pasando `role: "admin"`, intentar acceder a endpoints `/api/v1/admin/*` con token `client` (recibe `403 Forbidden`) y verificar aprovisionamiento controlado del administrador inicial por bootstrap/seed.

**Acceptance Scenarios**:

1. **Given** una solicitud pública de registro o edición, **When** intenta asignar o elevar rol a `admin`, **Then** el sistema lo impide; la cuenta administrativa inicial solo se aprovisiona por seed/bootstrap controlado.
2. **Given** una cuenta con baja lógica o deshabilitada (`008-perfil`), **When** intenta iniciar sesión o renovar tokens, **Then** el sistema rechaza toda autenticación y renovación.

---

### Edge Cases

- **Reúso de refresh token rotado (`DEC-142`)**: Revoca inmediatamente toda la familia de tokens de esa sesión.
- **Reemisión de verificación (`005-C`)**: Un enlace de verificación anterior reemplazado no puede usarse después de emitirse uno más reciente; cuenta ya verificada responde conflicto/idempotencia sin reenviar.
- **Secreto o token en auditoría/logs (`RF-25`)**: Nunca se registran contraseñas, refresh tokens, tokens de verificación ni tokens de restablecimiento en logs, respuestas o auditoría.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: System MUST allow visitors to register local `client` accounts with normalized unique email and strong password (≥ 8 characters, not equal to email), storing only salted cryptographic hashes (`RF03`, `HU-03`, `RN-27`).
- **FR-002**: System MUST issue signed short-lived access tokens and securely hashed rotating refresh tokens upon registration and valid login, rejecting invalid credentials with a generic message (`RF04`, `HU-04`, `DEC-142`).
- **FR-003**: System MUST require one-time email verification before permitting reservation creation or payment initiation, while allowing login and secure verification resend that invalidates prior unused tokens (`DEC-143`, `005-C`, `DEC-205`–`DEC-209`).
- **FR-004**: System MUST detect rotated refresh token reuse by revoking the entire token family, and MUST revoke only the current session's refresh token on logout (`DEC-142`, `DEC-147`).
- **FR-005**: System MUST support single-use password reset links with generic request responses and global session revocation upon successful password change (`DEC-144`).
- **FR-006**: System MUST support Google OAuth 2.0 / OIDC (PKCE) creating `client` accounts for new verified emails, blocking auto-takeover of existing password accounts, and supporting explicit authenticated account linking (`RF04`, `HU-05`, `DEC-146`).
- **FR-007**: System MUST enforce `client` and `admin` RBAC roles, prohibit public admin registration or self-role-escalation, block disabled/logically-deleted accounts from auth/refresh, and audit critical identity events without storing secrets (`RN-26`–`RN-28`, `RS03`, `RS04`, `DEC-145`).

### Key Entities

- **User**: Core identity aggregate (`Email`, `NormalizedEmail`, `PasswordHash`, `Role`: `client`/`admin`, `IsEmailVerified`, `Status`: `Active`/`Closed`, `SecurityVersion`, `DeletedAtUtc`, verification/password-reset/email-change token hashes and expirations, `UserProfile`).
- **RefreshToken**: Persisted session token (`UserId`, `FamilyId`, `TokenHash`, `IssuedAtUtc`, `ExpiresAtUtc`, `FamilyExpiresAtUtc`, `ConsumedAtUtc`, `RevokedAtUtc`, `ReplacedByTokenHash`, `SecurityVersion`).

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: 100% of administrative endpoints reject `client` tokens with unauthorized/forbidden responses (`AC04`, `RN-26`).
- **SC-002**: 100% of rotated refresh token reuse attempts revoke the token family and block subsequent refreshes (`AC04`, `DEC-142`).
- **SC-003**: 100% of unverified accounts are blocked from creating reservations or starting payments until email verification completes (`DEC-143`).
- **SC-004**: 0 plaintext passwords, refresh tokens, or reset/verification tokens appear in audit logs or API error bodies (`AC04`, `RN-28`).

## Assumptions

- Profile editing, email-change flow, and logical account closure are specified in `008-perfil`.
- Email delivery of verification and password reset tokens uses `004-notificaciones` (`ResendHttpEmailSender`) with `DevEmailTokenStore` available strictly in Development/Integration test environments.
- Google OAuth credentials (`GoogleOAuth__ClientId`, `GoogleOAuth__ClientSecret`) are supplied via environment configuration.
