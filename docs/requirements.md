# Especificación de Requerimientos Funcionales y No Funcionales — AutoDealership

## 1. Propósito y alcance

Este documento consolida el análisis funcional y no funcional de **AutoDealership** para la Etapa 1, integrando el estado real de validación de la Etapa 0, los 13 módulos funcionales del sistema, los requisitos no funcionales (diferenciando métricas definidas de objetivos pendientes de definición) y las preguntas abiertas que requieren confirmación antes de diseñar el esquema físico (Etapa 2) e implementar módulos comerciales.

---

## 2. Estado de validación de la Etapa 0

Revisión basada exclusivamente en la evidencia real registrada en el repositorio (commit `c8c8cfa`, rama `main`) y en las ejecuciones verificadas:

| Elemento evaluado | Estado | Evidencia / Observación |
|---|---|---|
| Compilación backend (.NET 10, 6 proyectos) | **Verificado** | `dotnet build AutoDealership.slnx`: 0 errores, 0 advertencias. |
| Pruebas unitarias backend (`xUnit`) | **Verificado** | `AutoDealership.UnitTests`: 2/2 aprobadas. |
| Pruebas de integración base (`xUnit`, dobles controlados) | **Verificado** | `AutoDealership.IntegrationTests`: 6/6 aprobadas (`/health/live`, `/health/ready`, CORS, CSRF Signed Double-Submit). |
| Frontend lint, Vitest y build (`React + Vite + TS`) | **Verificado** | `eslint` sin errores, Vitest 5/5 aprobadas, `tsc -b && vite build` exitoso. |
| `docker compose config` y `docker compose up --build` | **Verificado** | 4 contenedores levantados (`sqlserver` healthy, `azurite` healthy, `backend` en `localhost:5000`, `frontend` en `localhost:5173`) tras añadir `backend/.dockerignore` y `frontend/.dockerignore`. |
| Conectividad real SQL Server + Azurite vía `/health/live` y `/health/ready` | **Verificado** | `/health/live` respondió `200 OK`; `/health/ready` respondió `503` antes de crear `AutoDealershipDb` (confirmando no auto-migración) y `200 OK` (`sqlserver: Healthy`, `blobstorage: Healthy`) tras crear la base vacía. |
| Persistencia real de volúmenes (`sqlserver-data` y `azurite-data`) | **Verificado** | Tras `docker compose down` → `up -d` y reinicio de `sqlserver` y `azurite`, `AutoDealershipDb` y los archivos `/data/__azurite_db_blob__.json` persistieron y `/health/ready` volvió a `200 OK`. |
| Pruebas E2E smoke de Playwright (`e2e/specs/health.spec.ts`) | **Verificado** | 2/2 pruebas aprobadas en Chromium real contra el entorno Docker levantado. |
| Verificación CORS y emisión CSRF contra contenedor levantado | **Verificado** | `GET /api/security/csrf` con `Origin: http://localhost:5173` devolvió `200 OK`, `Access-Control-Allow-Origin: http://localhost:5173`, `Access-Control-Allow-Credentials: true` y cookie firmada `XSRF-TOKEN`. |
| Flujo real de sesión con cookies `HttpOnly` (`login` → `refresh` → `logout`) en navegador | **No verificado** | Solo existe la infraestructura preliminar (`AuthCookieOptions`, `CsrfTokenService`, `httpClient.ts`). Los endpoints de autenticación pertenecen a etapas posteriores. |
| Carga, lectura y borrado real de blobs en Azurite desde endpoints API | **No verificado** | Solo existe `AzureBlobStorageService` base y `BlobStorageHealthCheck`. Falta implementar el módulo de fotografías. |
| Pruebas de integración reales contra SQL Server y Azurite en `IntegrationTests` | **No verificado** | En Etapa 0 se aprobaron sustituciones controladas; las pruebas reales quedan como dependencia obligatoria a partir de Etapa 2/3. |
| Tablas de negocio, migraciones EF Core y módulos comerciales | **No aplicable** | Excluidos explícitamente del alcance de Etapa 0 y Etapa 1. |

> **Riesgos/dependencias registrados para siguientes etapas**: (1) Sustituir gradualmente los dobles de `IntegrationTests` por una suite adicional contra SQL Server y Azurite reales; (2) validar el flujo completo de cookie `HttpOnly` + `SameSite` + CSRF en navegador real al implementar el módulo de Autenticación.

---

## 3. Roles y matriz base de autorización

| Rol | Alcance general | Regla de autorización |
|---|---|---|
| **Visitante (No autenticado)** | Consulta catálogo público (`Available` y `Reserved`), ficha de vehículo, galería y registro como `Customer`. | Acceso público solo lectura + registro. |
| **Customer** | Portal público, gestión de su propio perfil, solicitud y consulta/cancelación de **sus propias** cotizaciones. | Propiedad estricta (`CustomerId == CurrentCustomerId`). |
| **Employee** | Panel administrativo limitado a los permisos granulares asignados (`Customers.View`, `Customers.Manage`, `Inventory.View`, `Inventory.Manage`, `VehicleImages.Manage`, `Quotations.View`, `Quotations.Manage`, `Sales.View`, `Sales.Create`). | Políticas de backend por *claim* de permiso. |
| **Administrator** | Control integral: todos los módulos operativos más capacidades **estrictamente exclusivas** (gestión de empleados, usuarios, administradores, roles y permisos, anulación de ventas, dashboard, reportes y auditoría). | Políticas exclusivas de rol `Administrator`. |

> **Principio obligatorio**: Ocultar menús o botones en React es únicamente una mejora de UX y **jamás** constituye un mecanismo de autorización. Toda regla se aplica en el backend mediante ASP.NET Core Authorization Policies.

---

## 4. Requerimientos funcionales por módulo

### 4.1 Módulo 1 — Autenticación y autorización

#### `RF-AUT-01`: Registro de cuenta de cliente
- **Descripción**: Permitir que un visitante cree una cuenta personal con rol `Customer`.
- **Actor responsable**: Visitante.
- **Precondiciones**: El correo electrónico no existe en el sistema.
- **Flujo principal**: El visitante completa nombre, apellidos, correo, teléfono y contraseña → el backend valida el DTO (FluentValidation) → dentro de una transacción crea el usuario en ASP.NET Core Identity (hash seguro), asigna rol `Customer` y crea el perfil `Customer` enlazado por `UserId`.
- **Flujos alternativos**: Correo duplicado (`409 Conflict`); contraseña no cumple política (`400 Bad Request`).
- **Reglas de negocio**: `RN-SEG-01`, `RN-SEG-02`, `RN-SEG-03`.
- **Resultado esperado**: Cuenta `Customer` creada y lista para autenticarse.
- **Criterios de aceptación**: Se persiste contraseña hasheada (nunca texto plano); el rol asignado es únicamente `Customer`; si falla la creación del perfil, la transacción revierte la creación del usuario.

#### `RF-AUT-02`: Inicio de sesión y emisión de sesión segura
- **Descripción**: Autenticar credenciales válidas emitiendo Access Token JWT en memoria y Refresh Token en cookie `HttpOnly`.
- **Actor responsable**: Customer, Employee, Administrator.
- **Precondiciones**: Cuenta registrada, activa (`IsActive = true`) y no bloqueada por *lockout*.
- **Flujo principal**: El usuario envía correo y contraseña → Identity valida hash y estado → el backend emite JWT de corta duración (con rol y permisos), persiste hash de Refresh Token con `FamilyId`, envía cookie `HttpOnly` de Refresh Token y emite/renueva cookie CSRF firmada.
- **Flujos alternativos**: Credenciales inválidas (`401 Unauthorized` con mensaje genérico e incremento de contador de intentos fallidos); cuenta bloqueada (`423 Locked`); cuenta inactiva (`403 Forbidden`).
- **Reglas de negocio**: `RN-SEG-01`, `RN-SEG-04`, `RN-SEG-05`.
- **Resultado esperado**: Usuario autenticado con contexto de rol/permisos en memoria del frontend.
- **Criterios de aceptación**: El frontend nunca escribe tokens en `localStorage`; la cookie de Refresh Token tiene `HttpOnly=true`.

#### `RF-AUT-03`: Renovación automática de sesión con rotación y detección de reutilización
- **Descripción**: Renovar el Access Token vencido o perdido tras recargar la página mediante el Refresh Token en cookie `HttpOnly`.
- **Actor responsable**: Customer, Employee, Administrator.
- **Precondiciones**: Existe cookie `HttpOnly` con Refresh Token válido y cookie/encabezado CSRF válido.
- **Flujo principal**: El cliente invoca `POST /api/auth/refresh` con `credentials: 'include'` y `X-XSRF-TOKEN` → el backend valida CSRF + `Origin` → busca el hash del token en SQL Server → marca el token anterior como reemplazado, emite un nuevo Refresh Token en la misma familia y devuelve un nuevo Access Token JWT.
- **Flujos alternativos**: Fallo CSRF (`403 Forbidden`); token expirado o revocado (`401 Unauthorized`); si el token ya había sido reemplazado (**reutilización detectada**), se revoca toda la familia de tokens del usuario y se responde `401 Unauthorized`.
- **Reglas de negocio**: `RN-SEG-05`, `RN-SEG-06`.
- **Resultado esperado**: Sesión renovada transparentemente sin exponer el Refresh Token a JavaScript.
- **Criterios de aceptación**: Un Refresh Token usado una segunda vez falla y revoca inmediatamente toda la familia de sesión.

#### `RF-AUT-04`: Cierre de sesión y revocación
- **Descripción**: Cerrar sesión revocando el Refresh Token actual y limpiando las cookies de sesión.
- **Actor responsable**: Customer, Employee, Administrator.
- **Precondiciones**: Sesión activa o cookie de Refresh Token presente.
- **Flujo principal**: El cliente invoca `POST /api/auth/logout` con protección CSRF → el backend marca el Refresh Token como revocado en BD y expira la cookie `HttpOnly`.
- **Flujos alternativos**: Fallo CSRF (`403 Forbidden`); cookie ausente (respuesta idempotente `204 No Content`).
- **Reglas de negocio**: `RN-SEG-05`, `RN-SEG-06`.
- **Resultado esperado**: El Refresh Token revocado no puede volver a usarse.
- **Criterios de aceptación**: Intentar `/api/auth/refresh` después de logout devuelve `401 Unauthorized`.

#### `RF-AUT-05`: Gestión de perfil propio y cambio de contraseña
- **Descripción**: Permitir al usuario autenticado actualizar sus datos personales propios y cambiar su contraseña.
- **Actor responsable**: Customer, Employee, Administrator.
- **Precondiciones**: Usuario autenticado.
- **Flujo principal**: El usuario consulta su perfil → edita campos permitidos (nombre, apellidos, teléfono, dirección) o cambia contraseña validando la actual → el backend actualiza el perfil y/o hash en Identity y revoca sesiones si cambia la contraseña.
- **Flujos alternativos**: Contraseña actual incorrecta (`400 Bad Request`); intento de enviar campos de rol/permiso ignorado por DTO estricto.
- **Reglas de negocio**: `RN-SEG-01`, `RN-SEG-03`.
- **Resultado esperado**: Perfil o contraseña actualizados sin alterar privilegios.
- **Criterios de aceptación**: Un usuario no puede modificar el perfil de otro usuario desde este endpoint.

#### `RF-AUT-06`: Recuperación de contraseña por correo electrónico
- **Descripción**: Permitir a cualquier usuario registrado solicitar y completar el restablecimiento seguro de su contraseña mediante un enlace con token temporal enviado por correo electrónico.
- **Actor responsable**: Visitante (usuario no autenticado), Customer, Employee, Administrator.
- **Precondiciones**: Servicio SMTP configurado (Mailpit en desarrollo local; SMTP seguro vía variables de entorno en producción).
- **Flujo principal**:
  1. El usuario solicita recuperación ingresando su correo electrónico (`POST /api/auth/forgot-password`).
  2. Si la cuenta existe y está activa, el backend genera un token seguro con expiración mediante ASP.NET Core Identity y envía un correo con el enlace de restablecimiento.
  3. El backend siempre responde con mensaje genérico exitoso sin revelar si el correo está registrado.
  4. El usuario envía el token y su nueva contraseña (`POST /api/auth/reset-password`); Identity valida el token, actualiza el hash, invalida el token usado y revoca todos los Refresh Tokens activos del usuario.
- **Flujos alternativos**: Token inválido, ya utilizado o expirado (`400 Bad Request`); exceso de solicitudes bloqueado por *rate limiting* (`429 Too Many Requests`).
- **Reglas de negocio**: `RN-SEG-01`, `RN-SEG-05`, `RN-SEG-09`.
- **Resultado esperado**: Contraseña restablecida de forma segura sin filtración de cuentas existentes ni registro de tokens en logs.
- **Criterios de aceptación**: Nunca se revela si el correo existe; nunca se registran tokens de recuperación en logs; el token no puede reutilizarse; se revocan sesiones previas al completar el restablecimiento.

---

### 4.2 Módulo 2 — Gestión de clientes

#### `RF-CLI-01`: Consultar y buscar directorio de clientes
- **Descripción**: Listar de forma paginada y buscar clientes por nombre, correo o teléfono.
- **Actor responsable**: Employee (`Customers.View`), Administrator.
- **Precondiciones**: Actor autenticado con permiso `Customers.View` o rol `Administrator`.
- **Flujo principal**: El actor consulta el listado paginado con filtros → el backend proyecta DTOs de solo lectura (`AsNoTracking`).
- **Flujos alternativos**: Sin permiso (`403 Forbidden`); sin coincidencias (lista vacía paginada).
- **Reglas de negocio**: `RN-SEG-07`.
- **Resultado esperado**: Listado paginado de clientes.
- **Criterios de aceptación**: Nunca se devuelven hashes de contraseña ni datos internos de Identity.

#### `RF-CLI-02`: Consultar ficha integral del cliente
- **Descripción**: Visualizar datos de contacto, cotizaciones asociadas y compras realizadas por un cliente.
- **Actor responsable**: Employee (`Customers.View`), Administrator.
- **Precondiciones**: Cliente existente y actor autorizado.
- **Flujo principal**: El actor solicita el detalle por `customerId` → el backend retorna perfil + resumen de cotizaciones y ventas vinculadas.
- **Flujos alternativos**: Cliente inexistente (`404 Not Found`); sin permiso (`403 Forbidden`).
- **Reglas de negocio**: `RN-SEG-07`.
- **Resultado esperado**: Vista consolidada del historial comercial del cliente.
- **Criterios de aceptación**: Los datos de cotizaciones y ventas se obtienen por relación, sin columnas duplicadas.

#### `RF-CLI-03`: Registrar, editar y desactivar clientes
- **Descripción**: Crear clientes presenciales, actualizar datos de contacto y desactivar lógicamente cuentas de cliente.
- **Actor responsable**: Employee (`Customers.Manage`), Administrator.
- **Precondiciones**: Actor autorizado con `Customers.Manage` o rol `Administrator`.
- **Flujo principal**: El actor envía DTO de alta o edición → el backend valida unicidad de correo y formato → guarda cambios; para baja lógica actualiza `IsActive = false` y revoca tokens activos.
- **Flujos alternativos**: Correo duplicado (`409 Conflict`); intento de borrado físico prohibido.
- **Reglas de negocio**: `RN-CLI-01`, `RN-SEG-04`.
- **Resultado esperado**: Cliente creado, actualizado o desactivado preservando integridad histórica.
- **Criterios de aceptación**: Un cliente con ventas o cotizaciones jamás se elimina físicamente.

---

### 4.3 Módulo 3 — Gestión de empleados

#### `RF-EMP-01`: Alta de empleados
- **Descripción**: Crear cuenta `Employee` en Identity y su perfil laboral en `Employees` con permisos iniciales.
- **Actor responsable**: Administrator.
- **Precondiciones**: Actor autenticado con rol `Administrator`.
- **Flujo principal**: El administrador ingresa datos personales, correo, código de empleado, cargo y lista de permisos del catálogo oficial → el backend ejecuta creación transaccional de usuario Identity + rol `Employee` + *claims* de permisos + entidad `Employee` + registro de auditoría.
- **Flujos alternativos**: Actor no es `Administrator` (`403 Forbidden`); correo o código de empleado duplicado (`409 Conflict`); permiso fuera del catálogo permitido (`400 Bad Request`).
- **Reglas de negocio**: `RN-SEG-07`, `RN-AUD-01`.
- **Resultado esperado**: Empleado provisionado con principio de mínimo privilegio.
- **Criterios de aceptación**: Un `Employee` nunca puede acceder a este endpoint aunque intente invocarlo directamente.

#### `RF-EMP-02`: Edición y consulta de empleados
- **Descripción**: Listar, buscar y actualizar datos laborales de empleados.
- **Actor responsable**: Administrator.
- **Precondiciones**: Rol `Administrator`.
- **Flujo principal**: El administrador consulta el directorio paginado y actualiza cargo, datos de contacto o código laboral.
- **Flujos alternativos**: Empleado inexistente (`404 Not Found`); código duplicado (`409 Conflict`).
- **Reglas de negocio**: `RN-SEG-07`.
- **Resultado esperado**: Información laboral actualizada.
- **Criterios de aceptación**: Solo `Administrator` puede listar o editar empleados.

#### `RF-EMP-03`: Desactivación y reactivación de empleados
- **Descripción**: Desactivar lógicamente a un empleado revocando inmediatamente sus sesiones activas.
- **Actor responsable**: Administrator.
- **Precondiciones**: Rol `Administrator`, empleado existente.
- **Flujo principal**: El administrador cambia el estado a inactivo → el backend actualiza `IsActive = false`, revoca todos los Refresh Tokens del empleado en la misma transacción y registra evento en auditoría.
- **Flujos alternativos**: Empleado no encontrado (`404 Not Found`).
- **Reglas de negocio**: `RN-SEG-04`, `RN-EMP-01`, `RN-AUD-01`.
- **Resultado esperado**: El empleado pierde acceso sin eliminar su historial de ventas o cotizaciones.
- **Criterios de aceptación**: Tras desactivar, cualquier intento de `/api/auth/refresh` del empleado devuelve `401`/`403`.

---

### 4.4 Módulo 4 — Gestión de roles y permisos

#### `RF-ROL-01`: Consultar catálogo oficial de permisos
- **Descripción**: Exponer el catálogo fijo de 9 permisos granulares asignables al rol `Employee`.
- **Actor responsable**: Administrator.
- **Precondiciones**: Rol `Administrator`.
- **Flujo principal**: El administrador consulta los permisos disponibles para asignarlos desde la UI administrativa.
- **Flujos alternativos**: Usuario no administrador (`403 Forbidden`).
- **Reglas de negocio**: `RN-SEG-07`, `RN-SEG-08`.
- **Resultado esperado**: Lista exacta de los 9 permisos aprobados.
- **Criterios de aceptación**: No expone permisos exclusivos de `Administrator` como asignables a `Employee`.

#### `RF-ROL-02`: Asignar y revocar permisos a un empleado
- **Descripción**: Actualizar el conjunto de *claims* de permisos de un empleado específico.
- **Actor responsable**: Administrator.
- **Precondiciones**: Rol `Administrator`, usuario destino tiene rol `Employee`.
- **Flujo principal**: El administrador envía la lista de códigos de permiso → el backend valida cada código contra el catálogo oficial → reemplaza *claims* de permiso en transacción y registra auditoría (antes/después).
- **Flujos alternativos**: Código de permiso no válido o exclusivo de administrador (`400 Bad Request`); usuario destino no es `Employee` (`409 Conflict`).
- **Reglas de negocio**: `RN-SEG-07`, `RN-SEG-08`, `RN-AUD-01`.
- **Resultado esperado**: Permisos actualizados y auditados.
- **Criterios de aceptación**: Los permisos exclusivos de `Administrator` (anulación de ventas, gestión de empleados/usuarios/roles) son rechazados si se intenta asignarlos a un `Employee`.

#### `RF-ROL-03`: Gestión de cuentas de administrador
- **Descripción**: Listar, crear y activar/desactivar cuentas con rol `Administrator` protegiendo la continuidad del sistema.
- **Actor responsable**: Administrator.
- **Precondiciones**: Rol `Administrator`.
- **Flujo principal**: El administrador crea una nueva cuenta `Administrator` o cambia el estado de otra cuenta existente → el backend valida que siempre permanezca al menos un administrador activo y que no se desactive a sí mismo → persiste y audita.
- **Flujos alternativos**: Intento de desactivar al último administrador activo o la propia cuenta (`409 Conflict`).
- **Reglas de negocio**: `RN-SEG-08`, `RN-AUD-01`.
- **Resultado esperado**: Control seguro de cuentas con privilegio máximo.
- **Criterios de aceptación**: Es imposible dejar el sistema sin al menos un `Administrator` activo.

---

### 4.5 Módulo 5 — Catálogo público

#### `RF-CAT-01`: Listar, buscar y filtrar vehículos públicos
- **Descripción**: Explorar vehículos `Available` y `Reserved` con paginación, búsqueda y filtros combinados.
- **Actor responsable**: Visitante, Customer.
- **Precondiciones**: Existen unidades en estado `Available` o `Reserved`.
- **Flujo principal**: El actor aplica filtros (marca, modelo, categoría, año, rango de precio, transmisión, combustible, condición) y ordenamiento → el backend retorna `PagedResult<CatalogVehicleDto>` con fotografía principal y estado.
- **Flujos alternativos**: Sin resultados (lista vacía); parámetros de paginación/rango inválidos (`400 Bad Request`).
- **Reglas de negocio**: `RN-INV-02`, `RN-INV-03`.
- **Resultado esperado**: Catálogo paginado, rápido y consistente.
- **Criterios de aceptación**: Nunca incluye unidades `Sold` ni `Inactive`; las unidades `Reserved` incluyen indicador explícito de estado reservado.

#### `RF-CAT-02`: Consultar ficha detallada y galería de un vehículo
- **Descripción**: Mostrar especificaciones técnicas completas, precio, estado y galería de fotografías de una unidad.
- **Actor responsable**: Visitante, Customer.
- **Precondiciones**: Unidad existente en estado `Available` o `Reserved`.
- **Flujo principal**: El actor solicita el detalle por `vehicleUnitId` → el backend retorna ficha técnica + listado ordenado de URLs de imágenes (Azure Blob Storage).
- **Flujos alternativos**: Unidad inexistente, `Sold` o `Inactive` (`404 Not Found`); si está `Reserved`, la vista muestra etiqueta `"Reservado"` y deshabilita la solicitud de cotización.
- **Reglas de negocio**: `RN-INV-02`, `RN-INV-03`, `RN-IMG-01`.
- **Resultado esperado**: Información detallada clara y precisa.
- **Criterios de aceptación**: Un vehículo `Reserved` no permite crear cotización ni en UI ni en API.

#### `RF-CAT-03`: Registrar visita a vehículo (`Vehicle Visits`)
- **Descripción**: Registrar de forma controlada y deduplicada la consulta de la ficha de un vehículo para alimentar estadísticas.
- **Actor responsable**: Visitante, Customer (evento disparado al abrir detalle).
- **Precondiciones**: Unidad visible públicamente.
- **Flujo principal**: Al cargar la ficha, se registra un evento `VehicleVisit` con fecha UTC, `VehicleUnitId` y huella de sesión/usuario si no existe visita previa dentro de la ventana de deduplicación.
- **Flujos alternativos**: Visita repetida dentro de la ventana de deduplicación (se ignora sin error).
- **Reglas de negocio**: `RN-ANA-01`.
- **Resultado esperado**: Métrica de visitas limpia, separada de cotizaciones y ventas.
- **Criterios de aceptación**: Recargar la ficha repetidamente en segundos no multiplica artificialmente las visitas.

---

### 4.6 Módulo 6 — Marcas y modelos

#### `RF-MAR-01`: Administrar catálogo de marcas (`Brand`)
- **Descripción**: Crear, listar, editar y desactivar marcas de automóviles.
- **Actor responsable**: Employee (`Inventory.Manage`), Administrator.
- **Precondiciones**: Permiso `Inventory.Manage` o rol `Administrator`.
- **Flujo principal**: El actor registra o edita una marca con nombre normalizado único.
- **Flujos alternativos**: Nombre de marca duplicado (`409 Conflict`); intento de eliminar marca con modelos asociados (bloqueado por integridad referencial).
- **Reglas de negocio**: `RN-INV-01`.
- **Resultado esperado**: Catálogo maestro de marcas normalizado sin duplicados.
- **Criterios de aceptación**: No se admiten dos marcas con el mismo nombre (insensible a mayúsculas/minúsculas).

#### `RF-MAR-02`: Administrar catálogo de modelos (`VehicleModel`)
- **Descripción**: Crear, listar, editar y desactivar modelos técnicos asociados a una marca.
- **Actor responsable**: Employee (`Inventory.Manage`), Administrator.
- **Precondiciones**: Permiso `Inventory.Manage` o rol `Administrator`; `Brand` existente.
- **Flujo principal**: El actor crea/edita un `VehicleModel` vinculado a `BrandId` con atributos técnicos del modelo (nombre, categoría, tipo de carrocería/especificación base).
- **Flujos alternativos**: Combinación `(BrandId, Name)` duplicada (`409 Conflict`); marca inexistente (`404 Not Found`).
- **Reglas de negocio**: `RN-INV-01`.
- **Resultado esperado**: Catálogo normalizado `Brand → VehicleModel` listo para asociar unidades físicas.
- **Criterios de aceptación**: Un modelo no puede existir sin una marca válida asociada.

---

### 4.7 Módulo 7 — Inventario de vehículos

#### `RF-INV-01`: Registrar unidad física (`VehicleUnit`)
- **Descripción**: Dar de alta un automóvil físico individual vinculado a un `VehicleModel` con precio en moneda oficial **`CRC` (Colón costarricense)**.
- **Actor responsable**: Employee (`Inventory.Manage`), Administrator.
- **Precondiciones**: Permiso `Inventory.Manage` o rol `Administrator`; `VehicleModel` existente.
- **Flujo principal**: El actor ingresa `VehicleModelId`, `VIN` único, año, color, kilometraje, transmisión, combustible, condición, precio de lista en `CRC` (precisión decimal exacta) y descripción → el backend valida reglas y persiste la unidad en estado inicial `Inactive` (hasta contar con al menos 3 fotografías válidas y confirmadas para pasar a `Available`).
- **Flujos alternativos**: `VIN` duplicado (`409 Conflict`); precio ≤ 0 o kilometraje < 0 (`400 Bad Request`).
- **Reglas de negocio**: `RN-INV-01`, `RN-INV-04`, `RN-IMG-02`, `RN-MON-01`.
- **Resultado esperado**: Unidad física creada en `Inactive` con `RowVersion` inicializado.
- **Criterios de aceptación**: El `VIN` es único en toda la base de datos y el precio usa precisión decimal exacta en `CRC`.

#### `RF-INV-02`: Editar unidad física con control de concurrencia optimista
- **Descripción**: Modificar atributos comerciales/técnicos de una unidad no vendida enviando su `RowVersion`.
- **Actor responsable**: Employee (`Inventory.Manage`), Administrator.
- **Precondiciones**: Permiso `Inventory.Manage` o rol `Administrator`; unidad en estado distinto de `Sold`.
- **Flujo principal**: El actor envía los cambios junto con el `RowVersion` actual → EF Core valida concurrencia y guarda cambios + auditoría.
- **Flujos alternativos**: Conflicto de `RowVersion` (`409 Conflict` solicitando recargar); intento de editar unidad `Sold` (`409 Conflict`).
- **Reglas de negocio**: `RN-INV-05`, `RN-CON-01`.
- **Resultado esperado**: Edición consistente sin sobrescrituras silenciosas.
- **Criterios de aceptación**: Dos ediciones simultáneas sobre la misma unidad provocan `409 Conflict` en la segunda.

#### `RF-INV-03`: Cambiar estado operativo del inventario (incluyendo reserva manual)
- **Descripción**: Permitir transiciones controladas entre `Available`, `Reserved` e `Inactive`, exigiendo validación en backend de al menos 3 fotografías confirmadas para pasar a `Available` y reserva estrictamente manual (`Available → Reserved`).
- **Actor responsable**: Employee (`Inventory.Manage`), Administrator.
- **Precondiciones**: Permiso `Inventory.Manage` o rol `Administrator`; unidad no vendida.
- **Flujo principal**: El actor solicita transición de estado enviando `RowVersion` → el backend valida la matriz de estados permitidos, verifica en BD que existan ≥ 3 fotografías confirmadas cuando el destino es `Available`, aplica el cambio y registra auditoría en `AuditLogs` dentro de la misma transacción.
- **Flujos alternativos**: Intento de pasar a `Available` con menos de 3 fotografías confirmadas en BD (`409 Conflict`); intento de cambiar manualmente a `Sold` (`409 Conflict`, exclusivo del módulo de Ventas); transición desde `Sold` bloqueada salvo anulación de venta por `Administrator`; conflicto de `RowVersion` (`409 Conflict`).
- **Reglas de negocio**: `RN-INV-02`, `RN-INV-03`, `RN-INV-05`, `RN-INV-06`, `RN-IMG-02`, `RN-CON-01`, `RN-AUD-01`.
- **Resultado esperado**: Estado de inventario actualizado respetando invariantes, concurrencia y auditoría.
- **Criterios de aceptación**: Ningún endpoint de inventario permite fijar `Status = Sold`; pasar a `Available` falla si hay menos de 3 fotografías confirmadas en SQL Server; la reserva `Available → Reserved` es exclusivamente manual.

---

### 4.8 Módulo 8 — Fotografías de vehículos

#### `RF-IMG-01`: Cargar fotografías de un vehículo
- **Descripción**: Subir una o múltiples fotografías de una `VehicleUnit` hacia Azure Blob Storage y persistir sus metadatos en SQL Server.
- **Actor responsable**: Employee (`VehicleImages.Manage`), Administrator.
- **Precondiciones**: Permiso `VehicleImages.Manage` o rol `Administrator`; unidad existente.
- **Flujo principal**: El backend valida MIME, firma binaria (*magic bytes*), tamaño máximo y cupo por vehículo → sube el binario a Azure Blob Storage con `BlobName` único → guarda metadatos en `VehicleImages`.
- **Flujos alternativos**: Archivo inválido o muy grande (`400 Bad Request`); si falla SQL Server tras subir el blob, se ejecuta compensación eliminando el blob recién subido.
- **Reglas de negocio**: `RN-IMG-01`, `RN-IMG-02`, `RN-IMG-03`, `RN-IMG-04`.
- **Resultado esperado**: Imagen disponible en galería sin guardar binarios en SQL Server.
- **Criterios de aceptación**: Cada vehículo admite al menos 3 fotografías (y hasta el límite máximo configurado, por defecto 15); SQL Server solo guarda referencias y metadatos.

#### `RF-IMG-02`: Definir imagen principal y reordenar galería
- **Descripción**: Marcar una fotografía como imagen principal (`IsPrimary = true`) y ajustar `SortOrder`.
- **Actor responsable**: Employee (`VehicleImages.Manage`), Administrator.
- **Precondiciones**: Permiso `VehicleImages.Manage` o rol `Administrator`; imágenes existentes para la unidad.
- **Flujo principal**: En una transacción, el backend desmarca la imagen principal previa (si existía), marca la nueva como principal y actualiza el orden.
- **Flujos alternativos**: Imagen no pertenece al vehículo indicado (`404 Not Found`).
- **Reglas de negocio**: `RN-IMG-03`.
- **Resultado esperado**: Exactamente una imagen principal por vehículo.
- **Criterios de aceptación**: Un índice único filtrado en SQL Server impedirá múltiples `IsPrimary = true` para el mismo vehículo.

#### `RF-IMG-03`: Eliminar fotografía de vehículo
- **Descripción**: Eliminar una fotografía removiendo sus metadatos de SQL Server y el archivo binario de Azure Blob Storage.
- **Actor responsable**: Employee (`VehicleImages.Manage`), Administrator.
- **Precondiciones**: Permiso `VehicleImages.Manage` o rol `Administrator`.
- **Flujo principal**: El backend elimina (o marca) el registro en SQL Server y solicita borrado del blob en Azure Blob Storage; si se eliminó la imagen principal, promueve la siguiente disponible (si existe).
- **Flujos alternativos**: Error transitorio en Blob Storage registrado en log para limpieza diferida sin dejar referencias rotas en SQL Server.
- **Reglas de negocio**: `RN-IMG-01`, `RN-IMG-03`.
- **Resultado esperado**: Galería sincronizada sin enlaces rotos.
- **Criterios de aceptación**: La URL eliminada deja de aparecer en catálogo y detalle.

---

### 4.9 Módulo 9 — Cotizaciones

#### `RF-COT-01`: Solicitar cotización de vehículo
- **Descripción**: Permitir a un `Customer` autenticado solicitar una cotización en `CRC` sobre un vehículo `Available`, con vigencia estándar de **15 días calendario** (`ValidUntilUtc = CreatedAtUtc + 15 días`).
- **Actor responsable**: Customer.
- **Precondiciones**: Cliente autenticado; unidad en estado `Available`; sin cotización activa (no expirada) previa del mismo cliente para esa unidad.
- **Flujo principal**: El cliente envía notas y preferencia de pago/contacto → el backend valida disponibilidad y unicidad activa → crea `Quotation` en estado `Pending` con *snapshot* del precio de lista en `CRC`, fecha `CreatedAtUtc` y vencimiento `ValidUntilUtc = CreatedAtUtc.AddDays(15)`.
- **Flujos alternativos**: Vehículo en estado `Reserved`, `Sold` o `Inactive` (`409 Conflict`); cotización activa duplicada (`409 Conflict`).
- **Reglas de negocio**: `RN-COT-01`, `RN-COT-02`, `RN-COT-05`, `RN-INV-02`, `RN-MON-01`.
- **Resultado esperado**: Cotización registrada con folio único y vigencia de 15 días calendario.
- **Criterios de aceptación**: Imposible crear cotización para un vehículo `Reserved`; `ValidUntilUtc` se persiste en UTC y se presenta en `America/Costa_Rica`.

#### `RF-COT-02`: Consultar y cancelar cotizaciones propias
- **Descripción**: Permitir a un `Customer` ver exclusivamente sus cotizaciones y cancelar aquellas aún abiertas.
- **Actor responsable**: Customer.
- **Precondiciones**: Cliente autenticado.
- **Flujo principal**: El backend filtra estrictamente por el `CustomerId` del token autenticado; ante cancelación valida estado abierto (`Pending`, `InReview`, `Quoted`) y cambia a `Cancelled`.
- **Flujos alternativos**: Intento de acceder o cancelar cotización de otro cliente (`403 Forbidden` o `404 Not Found`); intento de cancelar cotización ya cerrada/convertida (`409 Conflict`).
- **Reglas de negocio**: `RN-COT-03`, `RN-COT-04`.
- **Resultado esperado**: Aislamiento absoluto entre clientes.
- **Criterios de aceptación**: Ningún cliente puede leer ni modificar cotizaciones ajenas.

#### `RF-COT-03`: Bandeja operativa y asignación de cotizaciones
- **Descripción**: Listar, filtrar y asignar cotizaciones a empleados para su atención comercial.
- **Actor responsable**: Employee (`Quotations.View` / `Quotations.Manage`), Administrator.
- **Precondiciones**: Permiso correspondiente.
- **Flujo principal**: El actor filtra por estado, fecha, cliente o empleado → asigna un empleado pasando la cotización de `Pending` a `InReview` (con `RowVersion`).
- **Flujos alternativos**: Conflicto de concurrencia al tomar simultáneamente la misma cotización (`409 Conflict`).
- **Reglas de negocio**: `RN-COT-04`, `RN-CON-01`.
- **Resultado esperado**: Cotización asignada con responsable claro.
- **Criterios de aceptación**: Solo usuarios con `Quotations.Manage` o `Administrator` pueden asignar/modificar cotizaciones.

#### `RF-COT-04`: Responder, aprobar, rechazar o expirar cotizaciones
- **Descripción**: Emitir oferta comercial en `CRC` (precio cotizado, descuento, notas) respetando la vigencia de 15 días calendario y gestionar transiciones finales (sin reservar automáticamente el vehículo al aprobar).
- **Actor responsable**: Employee (`Quotations.Manage`), Administrator.
- **Precondiciones**: Permiso `Quotations.Manage` o `Administrator`; cotización en estado válido y no expirada (`ValidUntilUtc >= UtcNow`); unidad no vendida.
- **Flujo principal**: El empleado verifica vigencia en backend y registra precio ofertado en `CRC` → el estado pasa a `Quoted` → posteriormente puede pasar a `Approved` o `Rejected`; cualquier consulta u operación sobre una cotización con `ValidUntilUtc < UtcNow` la reconoce como `Expired`.
- **Flujos alternativos**: Cotización expirada (`409 Conflict`); transición inválida (`409 Conflict`); precio cotizado ≤ 0 (`400 Bad Request`).
- **Reglas de negocio**: `RN-COT-04`, `RN-COT-05`, `RN-INV-06`, `RN-CON-01`, `RN-MON-01`.
- **Resultado esperado**: Oferta formal visible para el cliente en `CRC`; la aprobación **no** reserva automáticamente el vehículo.
- **Criterios de aceptación**: Toda transición inválida o sobre cotización expirada es rechazada en backend sin depender exclusivamente de un proceso programado.

---

### 4.10 Módulo 10 — Ventas

#### `RF-VEN-01`: Registrar venta transaccional de vehículo
- **Descripción**: Formalizar la venta de una unidad física (venta directa o desde cotización aprobada) de forma atómica.
- **Actor responsable**: Employee (`Sales.Create`), Administrator.
- **Precondiciones**: Permiso `Sales.Create` o `Administrator`; cliente existente; unidad en estado `Available` o `Reserved`.
- **Flujo principal**: Usando `CreateExecutionStrategy().ExecuteAsync` + transacción explícita en SQL Server: (1) verifica estado y `RowVersion` de `VehicleUnit`; (2) crea `Sale` (`Completed`, folio único, precio final, descuento, método de pago, fecha UTC); (3) actualiza `VehicleUnit.Status = Sold`; (4) si proviene de cotización, actualiza esta a `ConvertedToSale`; (5) cancela demás cotizaciones abiertas de la misma unidad; (6) registra auditoría; (7) confirma (`Commit`).
- **Flujos alternativos**: Dos empleados intentan vender la misma unidad simultáneamente → `DbUpdateConcurrencyException` o estado ya `Sold` → `Rollback` y `409 Conflict`; precio final ≤ 0 (`400 Bad Request`).
- **Reglas de negocio**: `RN-VEN-01`, `RN-VEN-02`, `RN-VEN-03`, `RN-CON-01`, `RN-CON-02`.
- **Resultado esperado**: Venta atómica sin doble venta posible.
- **Criterios de aceptación**: Prueba concurrente confirma que exactamente una venta tiene éxito y la segunda recibe `409 Conflict`.

#### `RF-VEN-02`: Consultar historial y detalle de ventas
- **Descripción**: Listar y consultar comprobantes de ventas con filtros por fecha, cliente, vendedor y estado.
- **Actor responsable**: Employee (`Sales.View`), Administrator.
- **Precondiciones**: Permiso `Sales.View` o `Administrator`.
- **Flujo principal**: Consulta paginada con proyecciones de solo lectura.
- **Flujos alternativos**: Sin permiso (`403 Forbidden`); venta inexistente (`404 Not Found`).
- **Reglas de negocio**: `RN-SEG-07`.
- **Resultado esperado**: Historial financiero consultable con fechas mostradas en `America/Costa_Rica`.
- **Criterios de aceptación**: Incluye tanto ventas `Completed` como `Cancelled` claramente diferenciadas.

#### `RF-VEN-03`: Anular venta registrada (exclusivo de Administrator)
- **Descripción**: Anular de forma controlada y auditada una venta `Completed`, sin eliminación física, restaurando el inventario si no existe operación incompatible.
- **Actor responsable**: **Administrator** (exclusivo; no asignable a `Employee`).
- **Precondiciones**: Rol `Administrator`; venta en estado `Completed`; motivo de anulación obligatorio.
- **Flujo principal**: En transacción con `CreateExecutionStrategy()`: (1) verifica que la venta siga `Completed` (impidiendo anulaciones duplicadas); (2) actualiza estado a `Cancelled`, registra motivo, `CancelledByUserId` y `CancelledAtUtc`; (3) verifica que no exista otra operación incompatible sobre la unidad física; (4) actualiza la unidad al estado indicado (`Available` o `Inactive`); (5) registra entrada de auditoría.
- **Flujos alternativos**: Actor es `Employee` (`403 Forbidden`); venta ya anulada (`409 Conflict`); motivo vacío (`400 Bad Request`); operación incompatible en inventario (`409 Conflict`).
- **Reglas de negocio**: `RN-VEN-04`, `RN-VEN-05`, `RN-SEG-08`, `RN-AUD-01`.
- **Resultado esperado**: Venta conservada históricamente como `Cancelled` e inventario restaurado de forma segura.
- **Criterios de aceptación**: Jamás se ejecuta `DELETE` sobre `Sales`; una venta anulada no puede anularse dos veces.

---

### 4.11 Módulo 11 — Dashboard y estadísticas

#### `RF-DSH-01`: Consultar KPIs ejecutivos y estado del inventario
- **Descripción**: Presentar indicadores clave de desempeño comercial y resumen de unidades por estado (`Available`, `Reserved`, `Sold`, `Inactive`).
- **Actor responsable**: Administrator.
- **Precondiciones**: Rol `Administrator`.
- **Flujo principal**: El administrador selecciona rango de fechas (presentado en `America/Costa_Rica`, consultado en UTC) → el backend retorna agregados de solo lectura: ventas e ingresos (diarios, mensuales, anuales), cotizaciones pendientes, tasa de conversión e inventario por estado.
- **Flujos alternativos**: Rango inválido (`400 Bad Request`); sin datos (KPIs en `0`).
- **Reglas de negocio**: `RN-ANA-01`, `RN-ANA-02`, `RN-SEG-08`.
- **Resultado esperado**: Tablero interactivo renderizado con Recharts.
- **Criterios de aceptación**: Los ingresos y unidades vendidas excluyen ventas `Cancelled`.

#### `RF-DSH-02`: Consultar rankings de vehículos más visitados y más vendidos
- **Descripción**: Comparar tráfico de visitas (`VehicleVisits`) frente a volumen real de ventas (`Sales`) por modelo/unidad sin mezclar métricas.
- **Actor responsable**: Administrator.
- **Precondiciones**: Rol `Administrator`.
- **Flujo principal**: El backend agrega rankings separados para top vehículos visitados y top modelos/marcas vendidas en el período.
- **Flujos alternativos**: Período sin registros (listas vacías).
- **Reglas de negocio**: `RN-ANA-01`, `RN-ANA-02`.
- **Resultado esperado**: Visibilidad clara de interés vs. cierre comercial.
- **Criterios de aceptación**: Visitas, cotizaciones y ventas se presentan como series independientes.

---

### 4.12 Módulo 12 — Reportes

#### `RF-REP-01`: Generar reportes comerciales filtrables
- **Descripción**: Proveer vistas tabulares paginadas de ventas, embudo de cotizaciones, antigüedad de inventario y visitas vs. conversión.
- **Actor responsable**: Administrator.
- **Precondiciones**: Rol `Administrator`; rango de fechas acotado.
- **Flujo principal**: El administrador elige reporte y filtros (fechas, marca, vendedor, estado) → el backend retorna filas paginadas y totales.
- **Flujos alternativos**: Rango de fechas faltante o excede máximo permitido (`400 Bad Request`).
- **Reglas de negocio**: `RN-ANA-02`, `RN-ANA-03`.
- **Resultado esperado**: Reportes precisos y consistentes con el dashboard.
- **Criterios de aceptación**: Los totales del reporte de ventas coinciden exactamente con los KPIs del dashboard para el mismo rango.

#### `RF-REP-02`: Exportar reportes en formato CSV
- **Descripción**: Descargar los resultados de un reporte comercial en formato CSV seguro.
- **Actor responsable**: Administrator.
- **Precondiciones**: Rol `Administrator`; filtros válidos.
- **Flujo principal**: El backend genera CSV en UTF-8 con sanitización contra inyección de fórmulas (`=`, `+`, `-`, `@`) y fechas formateadas en `America/Costa_Rica`.
- **Flujos alternativos**: Sin permiso (`403 Forbidden`); rango inválido (`400 Bad Request`).
- **Reglas de negocio**: `RN-ANA-03`.
- **Resultado esperado**: Archivo `.csv` descargable y seguro.
- **Criterios de aceptación**: Campos que inicien con `=`, `+`, `-`, `@` son neutralizados antes de exportar.

---

### 4.13 Módulo 13 — Auditoría e historial de operaciones

#### `RF-AUD-01`: Registro automático de auditoría de operaciones críticas
- **Descripción**: Registrar en un historial inmutable quién, cuándo (UTC), qué acción y sobre qué entidad se ejecutaron operaciones sensibles (creación/anulación de ventas, cambios de estado de inventario, cambios de permisos, alta/desactivación de empleados y administradores).
- **Actor responsable**: Sistema (transversal a acciones de Customer/Employee/Administrator).
- **Precondiciones**: Ejecución de una operación auditable.
- **Flujo principal**: Dentro de la misma transacción de la operación comercial (para no perder trazabilidad), se inserta un registro `AuditLog` inmutable con actor, acción, entidad, identificador, resumen/valores relevantes y marca temporal UTC.
- **Flujos alternativos**: Si la operación comercial revierte (`Rollback`), no queda auditoría fantasma de un cambio que no ocurrió.
- **Reglas de negocio**: `RN-AUD-01`, `RN-AUD-02`.
- **Resultado esperado**: Trazabilidad completa y confiable.
- **Criterios de aceptación**: Los registros de auditoría nunca se actualizan ni eliminan desde la aplicación.

#### `RF-AUD-02`: Consulta del historial de auditoría
- **Descripción**: Permitir al `Administrator` consultar y filtrar la bitácora de operaciones por fecha, actor, entidad y tipo de acción.
- **Actor responsable**: Administrator.
- **Precondiciones**: Rol `Administrator`.
- **Flujo principal**: Consulta paginada de solo lectura ordenada descendentemente por `OccurredAtUtc`.
- **Flujos alternativos**: Usuario no administrador (`403 Forbidden`).
- **Reglas de negocio**: `RN-SEG-08`, `RN-AUD-02`.
- **Resultado esperado**: Visibilidad completa de cambios críticos del sistema.
- **Criterios de aceptación**: Solo `Administrator` puede acceder a `/api/audit-logs`.

---

## 5. Requerimientos no funcionales (RNF)

Se distingue explícitamente entre **requisitos medibles definidos** y **objetivos que aún requieren definición del usuario/negocio**.

| ID | Categoría | Requisito medible definido | Objetivo pendiente de definición |
|---|---|---|---|
| `RNF-01` | **Seguridad** | Contraseñas hasheadas con ASP.NET Core Identity; Access Token JWT de **15 minutos** solo en memoria (0 uso de `localStorage`); Refresh Token de **7 días** solo en cookie `HttpOnly` con rotación y detección de reutilización; *lockout* de **5 intentos fallidos / 15 minutos**; CSRF Signed Double-Submit + validación `Origin`/`Referer`; recuperación de contraseña segura sin enumeración de correos y con *rate limiting*; CORS explícito sin `*`; autorización backend en 100% de endpoints protegidos; 0 secretos en Git. | Ninguno crítico (parámetros de sesión y bloqueo aprobados en `P-06`). |
| `RNF-02` | **Rendimiento** | Paginación obligatoria en todos los listados (máximo 50–100 registros por página); consultas de lectura con `AsNoTracking()` y proyección directa a DTO; agregaciones de dashboard ejecutadas en SQL Server; imágenes servidas fuera de SQL Server (Azure Blob Storage). | SLA cuantitativo de latencia (ej. p95 < 300 ms en catálogo, p95 < 800 ms en dashboard) según entorno de despliegue. |
| `RNF-03` | **Escalabilidad** | Monolito modular stateless en la capa API (sin estado de sesión en memoria del servidor, salvo llaves compartidas de DataProtection en multi-instancia), apto para escalado vertical y horizontal básico detrás de balanceador. | Volumen esperado de usuarios concurrentes y tamaño máximo del catálogo/inventario. |
| `RNF-04` | **Disponibilidad** | Endpoints `/health/live` y `/health/ready` operativos; reconexión automática ante fallos transitorios de SQL Server (`EnableRetryOnFailure`). | SLA oficial de disponibilidad (ej. 99.5%) y ventanas de mantenimiento. |
| `RNF-05` | **Mantenibilidad** | Separación estricta en 4 capas (`Domain`, `Application`, `Infrastructure`, `Api`), 0 dependencias externas en `Domain`, frontend modular MVP idiomático, compilación con 0 errores y linters en verde. | Política de cobertura mínima de pruebas en CI/CD. |
| `RNF-06` | **Usabilidad y accesibilidad** | Interfaz en español, diseño responsivo (escritorio y móvil), fechas en `America/Costa_Rica`, estados explícitos de carga/vacío/error y componentes accesibles base de shadcn/ui (navegación por teclado y etiquetas ARIA). | Nivel formal de cumplimiento WCAG (ej. WCAG 2.1 AA). |
| `RNF-07` | **Auditoría** | Tabla `AuditLogs` en SQL Server escrita dentro de la misma transacción de la operación auditable; inmutable desde la aplicación (sin operaciones `UPDATE`/`DELETE` expuestas y con permisos de BD restringidos para la cuenta de aplicación); consulta exclusiva de `Administrator`; cero contraseñas, tokens o secretos registrados. *(Nota: la inmutabilidad no es absoluta frente a un DBA/administrador de infraestructura con privilegios superiores).* | Plazo obligatorio de retención legal/comercial de registros de auditoría en producción. |
| `RNF-08` | **Integridad de datos** | Normalización hasta 3FN en SQL Server; `VIN` único; 1 sola imagen principal por vehículo; 1 sola venta `Completed` por vehículo; `RowVersion` en entidades críticas; `ON DELETE RESTRICT` en historiales; cero borrado físico de ventas o clientes con historial. | Ninguno crítico (reglas ya aprobadas). |
| `RNF-09` | **Manejo de errores** | 100% de errores HTTP de la API devueltos en formato estándar RFC 7807 (`application/problem+json`) sin exponer *stack traces* en producción; códigos HTTP semánticos (`400`, `401`, `403`, `404`, `409`, `500`, `503`). | Integración futura con plataforma centralizada de monitoreo (ej. Application Insights / Seq). |
| `RNF-10` | **Protección de información personal (PII)** | Aislamiento estricto de datos de clientes; nunca registrar contraseñas, tokens ni datos sensibles completos en logs; acceso a directorio de clientes restringido por permiso `Customers.View`. | Requisitos legales locales específicos (ej. anonimización ante solicitud de supresión de datos). |
| `RNF-11` | **Respaldos y recuperación** | Volúmenes persistentes en desarrollo; migraciones versionadas en Git y aplicadas solo de forma explícita (nunca auto-migración al arranque). | RPO/RTO objetivo y frecuencia de respaldos automatizados en producción (SQL Server + Azure Blob Storage). |
| `RNF-12` | **Pruebas y calidad** | Suites separadas: `UnitTests` (xUnit), `IntegrationTests` (xUnit, incluyendo pruebas reales contra SQL Server y Azurite en etapas posteriores), `Vitest` (frontend) y `Playwright` (E2E); uso exclusivo de datos sintéticos. | Umbral numérico de cobertura requerido por etapa. |

---

## 6. Decisiones funcionales y operativas aprobadas (Cierre de Etapa 1)

Todas las definiciones que habían quedado abiertas (`P-01` a `P-06`) y `ADR-010` han sido **resueltas y aprobadas**:

1. **`ADR-010` (Auditoría — Aprobado)**: Tabla `AuditLogs` en SQL Server escrita en la misma transacción de la operación auditable, inmutable desde la aplicación, con permisos de BD restringiendo `UPDATE`/`DELETE`, consulta exclusiva para `Administrator`, sin almacenar contraseñas/tokens/secretos y documentando la limitación técnica frente a privilegios superiores de infraestructura/DBA.
2. **`P-01` (Fotografías y publicación — Resuelto)**: Toda `VehicleUnit` requiere **al menos 3 fotografías válidas cargadas en Azure Blob Storage y confirmadas en SQL Server** antes de poder pasar a estado `Available`, validado estrictamente en el backend.
3. **`P-02` (Vigencia de cotizaciones — Resuelto)**: Vigencia estándar de **15 días calendario** (`ValidUntilUtc = CreatedAtUtc + 15 días`), evaluada dinámicamente (`ValidUntilUtc < UtcNow`) en cada consulta y operación (sin depender exclusivamente de procesos programados) y presentada en `America/Costa_Rica`.
4. **`P-03` (Moneda — Resuelto)**: Moneda oficial y única del MVP: **`CRC — Colón costarricense`**, utilizando precisión decimal exacta (`decimal` / `DECIMAL(18,2)`, nunca punto flotante) y sin conversión multimoneda en el MVP.
5. **`P-04` (Recuperación de contraseña — Resuelto)**: Incluida en el MVP mediante correo electrónico (**Mailpit** como emulador SMTP en desarrollo local y SMTP configurable por variables de entorno en producción), con tokens seguros y temporales, sin enumeración de correos, sin tokens en logs, invalidación de tokens usados/expirados y protección contra abuso (*rate limiting*).
6. **`P-05` (Reserva de vehículos — Resuelto)**: Transición `Available → Reserved` **exclusivamente manual** mediante empleado con `Inventory.Manage` o `Administrator`; aprobar una cotización **no** reserva automáticamente el vehículo.
7. **`P-06` (Sesiones y bloqueo — Resuelto)**: Access Token **15 minutos** (en memoria), Refresh Token **7 días** (cookie `HttpOnly` con rotación y detección de reutilización), *lockout* de **5 intentos fallidos** por **15 minutos** mediante ASP.NET Core Identity, manteniendo revocación de sesiones y protección CSRF.
