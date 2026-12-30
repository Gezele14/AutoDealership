# Diseño de Seguridad, Autenticación y Autorización — AutoDealership

## 1. Estado actual vs. alcance futuro (transparencia técnica)

| Capacidad de seguridad | Estado actual (Etapa 0/1) | Etapa de implementación |
|---|---|---|
| CORS explícito con `AllowCredentials` (sin `*`) | **Implementado y probado** (`CorsOptions`) | Etapa 0 |
| Configuración de cookies `AuthCookieOptions` (`HttpOnly`, `Secure`, `SameSite`) | **Implementado** | Etapa 0 |
| CSRF Signed Double-Submit (`IDataProtectionProvider` + `FixedTimeEquals` + `Origin`/`Referer`) | **Implementado y probado** (`CsrfTokenService`, `CsrfProtectionMiddleware`, `GET /api/security/csrf`) | Etapa 0 |
| `httpClient.ts` (JWT solo en memoria, 0 uso de `localStorage`, `credentials: 'include'`, `X-XSRF-TOKEN`) | **Implementado y probado** | Etapa 0 |
| ASP.NET Core Identity (`ApplicationUser`, `ApplicationRole`, `RefreshTokens`) | **Solo diseñado (pendiente)** | Etapa 2 (BD) / Etapa 3 (Auth) |
| Emisión/validación JWT (15 min), rotación y detección de reutilización de Refresh Tokens (7 días), *lockout* (5 intentos / 15 min) y logout | **Solo diseñado (pendiente)** | Etapa 3 |
| Recuperación de contraseña por correo (Mailpit en local / SMTP seguro en producción) | **Solo diseñado (pendiente)** | Etapa 3 |
| Políticas de autorización por rol y 9 permisos granulares de `Employee` | **Solo diseñado (pendiente)** | Etapa 3 |

---

## 2. Identidad y contraseñas (ASP.NET Core Identity)

- **Almacenamiento seguro**: contraseñas hasheadas exclusivamente mediante `IPasswordHasher<ApplicationUser>` de ASP.NET Core Identity (PBKDF2 con sal aleatoria por usuario). Prohibido almacenar o registrar contraseñas en texto plano.
- **Política de contraseñas**: mínimo 8–12 caracteres, combinando mayúscula, minúscula, dígito y carácter especial.
- **Bloqueo ante fuerza bruta (*lockout*)**: gestionado nativamente por ASP.NET Core Identity con los parámetros aprobados (**5 intentos fallidos** → bloqueo de **15 minutos**).
- **Separación Identity vs. Dominio**: `ApplicationUser` reside en `Infrastructure`; `Customer` y `Employee` en `Domain` enlazan por `UserId` sin duplicar credenciales.

---

## 3. Sesiones, parámetros aprobados y bloqueo

### Parámetros oficiales de sesión y bloqueo (aprobados)

| Parámetro | Valor aprobado | Aplicación por entorno |
|---|---|---|
| **Access Token (JWT)** | **15 minutos** | Igual en desarrollo y producción; almacenado **exclusivamente en memoria** (nunca `localStorage`). |
| **Refresh Token** | **7 días** | Igual en desarrollo y producción; exclusivamente en cookie `HttpOnly` (`Secure=false`/`SameSite=Lax` en HTTP `localhost` local; `Secure=true`/`SameSite=Strict` en HTTPS producción). |
| **Intentos fallidos máximos** | **5 intentos** | Aplicado por ASP.NET Core Identity en todos los entornos (sobrescribible solo en pruebas automatizadas). |
| **Duración del bloqueo (*lockout*)** | **15 minutos** | Aplicado por ASP.NET Core Identity en todos los entornos. |

### 3.1 Access Token (JWT)
- **Vida útil corta**: **15 minutos**.
- **Firma**: HMAC-SHA256 (`HS256`) usando `JWT_SIGNING_KEY` (mínimo 32 bytes) cargada exclusivamente por variable de entorno o `dotnet user-secrets`.
- **Almacenamiento en cliente**: **únicamente en memoria** dentro del módulo `httpClient.ts` / `AuthContext`. Prohibido usar `localStorage` o `sessionStorage` para mitigar exfiltración por XSS.
- **Claims incluidos**: `sub` (`UserId`), `role` (`Customer` | `Employee` | `Administrator`), `permission` (lista de permisos asignados en caso de `Employee`), `jti`, `iat`, `exp`.

### 3.2 Refresh Token (Cookie `HttpOnly`)
- **Inaccesible desde JavaScript**: emitido exclusivamente en la cookie `autodealership_refresh` con `HttpOnly = true` y `Path = /api/auth`.
- **Persistencia segura**: nunca se guarda el valor plano en SQL Server; se persiste únicamente su hash **SHA-256**, junto con `UserId`, `FamilyId`, `ExpiresAtUtc`, `CreatedAtUtc`, `RevokedAtUtc` y `ReplacedByTokenHash`.
- **Renovación al recargar la página (*silent refresh*)**: al perderse el Access Token de memoria tras un *page reload*, la SPA invoca `POST /api/auth/refresh` (con `credentials: 'include'` y encabezado `X-XSRF-TOKEN`); si la cookie es válida, recibe un nuevo Access Token en memoria.
- **Rotación y detección de reutilización**:
  1. Cada `POST /api/auth/refresh` válido marca el token actual como revocado/reemplazado y genera uno nuevo en la misma `FamilyId`.
  2. Si llega un Refresh Token cuyo estado ya es **revocado o reemplazado**, se interpreta como posible robo de cookie: el backend revoca **todos los tokens activos de esa `FamilyId`** (y registra evento en `AuditLogs`), forzando nuevo inicio de sesión (`401 Unauthorized`).
- **Revocación de sesiones**:
  - En `POST /api/auth/logout`: revoca el token actual y expira la cookie en el navegador.
  - Al desactivar un usuario (`IsActive = false`) o cambiar contraseña: se revocan inmediatamente todos sus Refresh Tokens activos.

---

## 4. Protección CSRF (Signed Double-Submit Cookie + Validación de Origen)

Toda petición mutante (`POST`, `PUT`, `PATCH`, `DELETE`) sobre rutas autenticadas por cookie (`/api/auth/refresh`, `/api/auth/logout`) o que porte la cookie `autodealership_refresh` pasa por `CsrfProtectionMiddleware`:

1. **Validación de `Origin`/`Referer`**: el origen de la petición debe coincidir exactamente con la lista explícita `Cors:AllowedOrigins` (ej. `http://localhost:5173`).
2. **Cookie + Encabezado**: deben existir ambos (`XSRF-TOKEN` y `X-XSRF-TOKEN`).
3. **Comparación en tiempo constante**: `CryptographicOperations.FixedTimeEquals` previene ataques de temporización.
4. **Autenticidad criptográfica y vigencia**: el token es generado y verificado con `IDataProtectionProvider` (`ITimeLimitedDataProtector`, 12 h), impidiendo que un atacante inyecte un valor arbitrario igual en cookie y encabezado (*cookie tossing*).

---

## 5. Coherencia de cookies y CORS (Desarrollo vs. Producción)

| Aspecto | Desarrollo local (`Docker / localhost`) | Producción (HTTPS obligatorio) |
|---|---|---|
| Origen Frontend | `http://localhost:5173` | `https://<dominio-frontend>` |
| Origen Backend | `http://localhost:5000` | `https://<dominio-api>` |
| CORS | `WithOrigins("http://localhost:5173").AllowCredentials()` (nunca `*`) | Lista explícita HTTPS + `AllowCredentials()` |
| Refresh Cookie | `HttpOnly=true`, `SameSite=Lax`, `Secure=false` (`AuthCookies:Secure`) | `HttpOnly=true`, `SameSite=Strict` (o `Lax` según topología), `Secure=true` |
| CSRF Cookie | `HttpOnly=false`, `SameSite=Lax`, `Secure=false`, `Path=/` | `HttpOnly=false`, `SameSite=Strict`, `Secure=true`, `Path=/` |

> En desarrollo local, `http://localhost:5173` y `http://localhost:5000` son **distintos orígenes** (exigen CORS con `AllowCredentials`), pero pertenecen al **mismo sitio (*same-site*)**, por lo que `SameSite=Lax` permite el envío consistente de cookies `HttpOnly`.

---

## 6. Modelo de autorización granular (Backend-enforced)

Toda regla de autorización se aplica en ASP.NET Core mediante políticas declarativas `[Authorize(Policy = ...)]`:

| Política backend | Quién tiene acceso |
|---|---|
| `CustomerOnly` | `Customer` |
| `Customers.View` | `Administrator` o `Employee` con claim `permission = Customers.View` (o `Customers.Manage`) |
| `Customers.Manage` | `Administrator` o `Employee` con claim `permission = Customers.Manage` |
| `Inventory.View` | `Administrator` o `Employee` con claim `permission = Inventory.View` (o `Inventory.Manage`) |
| `Inventory.Manage` | `Administrator` o `Employee` con claim `permission = Inventory.Manage` |
| `VehicleImages.Manage` | `Administrator` o `Employee` con claim `permission = VehicleImages.Manage` |
| `Quotations.View` | `Administrator` o `Employee` con claim `permission = Quotations.View` (o `Quotations.Manage`) |
| `Quotations.Manage` | `Administrator` o `Employee` con claim `permission = Quotations.Manage` |
| `Sales.View` | `Administrator` o `Employee` con claim `permission = Sales.View` (o `Sales.Create`) |
| `Sales.Create` | `Administrator` o `Employee` con claim `permission = Sales.Create` |
| `AdminOnly` | **Exclusivamente `Administrator`**: anulación de ventas, gestión de empleados/usuarios/administradores/roles/permisos, dashboard, reportes y auditoría. |

---

## 7. Gestión de secretos y protección de datos

- **Cero secretos en Git**: `.env`, `.env.local` y `appsettings.Local.json` excluidos en `.gitignore`.
- **Fail-fast al arranque**: `DatabaseOptions` y `BlobStorageOptions` (y en Etapa 3 `JwtOptions`) rechazan al iniciar la aplicación cualquier valor vacío o con marcador `CHANGE_ME`.
---

## 8. Recuperación de contraseña por correo electrónico

- **Desarrollo local**: se utilizará **Mailpit** como emulador SMTP en Docker Compose (captura correos localmente sin enviar correo real).
- **Producción**: servicio SMTP externo configurable mediante variables de entorno o secretos seguros (`Smtp:Host`, `Smtp:Port`, `Smtp:Username`, `Smtp:Password`, `Smtp:FromAddress`, TLS obligatorio).
- **Requisitos de seguridad obligatorios**:
  1. **Tokens seguros y con expiración**: generados mediante el proveedor de tokens de ASP.NET Core Identity con vida útil limitada.
  2. **Sin enumeración de usuarios**: `POST /api/auth/forgot-password` siempre responde con un mensaje genérico (`200 OK` / `202 Accepted`) sin revelar si el correo está registrado o activo.
  3. **Cero tokens en logs**: ni el token de recuperación ni el enlace completo deben escribirse jamás en logs de aplicación ni en `AuditLogs`.
  4. **Invalidación estricta**: los tokens usados o expirados quedan invalidados inmediatamente; al completar el restablecimiento, se revocan todos los Refresh Tokens activos del usuario.
  5. **Protección contra abuso**: aplicar *rate limiting* por IP y por dirección de correo en `/api/auth/forgot-password` y `/api/auth/reset-password` (`429 Too Many Requests`).

---

## 9. Auditoría y limitación técnica de inmutabilidad

- Los registros de `AuditLogs` se insertan en la misma transacción de la operación auditable, la aplicación no expone `UPDATE` ni `DELETE` y la cuenta de SQL Server utilizada por la aplicación tendrá permisos restringidos para impedir modificaciones o eliminaciones sobre `AuditLogs`.
- **Limitación técnica documentada**: esta inmutabilidad protege contra alteraciones desde la aplicación o su cuenta de base de datos, pero **no es absoluta** frente a un administrador de infraestructura o DBA con privilegios superiores (`sysadmin` / acceso directo al motor SQL Server).
