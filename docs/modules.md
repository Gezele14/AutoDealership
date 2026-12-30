# Módulos y Límites del Sistema — AutoDealership

Este documento define los módulos funcionales del monolito modular **AutoDealership**, sus límites de responsabilidad, entidades conceptuales, permisos requeridos y dependencias permitidas para evitar duplicación de lógica de negocio.

---

## 1. Mapa de módulos y fronteras

Cada módulo reside lógicamente en `Application/Modules/<Modulo>` (y su correspondiente controlador en `Api/Controllers`), interactuando con otros módulos únicamente mediante contratos explícitos de `Application` o dentro de una transacción coordinada por `IUnitOfWork`.

| # | Módulo | Área | Dueño de las entidades conceptuales |
|---|---|---|---|
| 1 | **Authentication & Profile** | Transversal | `ApplicationUser` (Identity), `RefreshToken` |
| 2 | **Customers** | Portal + Admin | `Customer` |
| 3 | **Employees** | Admin (Exclusivo) | `Employee` |
| 4 | **Roles & Permissions** | Admin (Exclusivo) | `ApplicationRole`, `UserPermissionClaim` |
| 5 | **Brands & Models** | Admin | `Brand`, `VehicleModel`, `VehicleCategory` |
| 6 | **Vehicle Inventory** | Admin | `VehicleUnit` |
| 7 | **Vehicle Images** | Portal + Admin | `VehicleImage` |
| 8 | **Public Catalog & Visits** | Portal Público | `VehicleVisit` (lectura de `VehicleUnit` + `VehicleImage`) |
| 9 | **Quotations** | Portal + Admin | `Quotation` |
| 10 | **Sales** | Admin | `Sale` |
| 11 | **Analytics & Reports** | Admin (Exclusivo) | Proyecciones de solo lectura (sin tablas propias) |
| 12 | **Audit Trail** | Transversal / Admin | `AuditLog` |

---

## 2. Especificación detallada por módulo

### 2.1 Authentication & Profile
- **Objetivo**: Gestionar registro de clientes, autenticación, emisión/rotación/revocación de tokens (Access Token 15 min, Refresh Token 7 días, *lockout* 5 intentos / 15 min), recuperación de contraseña por correo (Mailpit local / SMTP producción), protección CSRF y edición del perfil propio.
- **Funcionalidades**: Registro `Customer`, login, silent refresh con rotación y detección de reutilización, logout, recuperación de contraseña (`forgot-password` / `reset-password`), cambio de contraseña, consulta/edición de perfil propio, emisión de token CSRF.
- **Entidades conceptuales**: `ApplicationUser`, `RefreshToken`.
- **Operaciones principales**: `RegisterCustomer`, `Login`, `RefreshSession`, `Logout`, `ForgotPassword`, `ResetPassword`, `RevokeAllUserSessions`, `GetMyProfile`, `UpdateMyProfile`, `ChangePassword`.
- **Dependencias**: `Customers` (creación de perfil inicial al registrar), `Employees` (lectura de perfil propio), `IEmailService` (Mailpit/SMTP), `Audit Trail` (eventos críticos de seguridad).
- **Permisos necesarios**: Público para registro/login/recuperación/CSRF; autenticado para perfil propio/logout.
- **Eventos / cambios de estado**: `UserRegistered`, `RefreshTokenRotated`, `RefreshTokenReuseDetected`, `PasswordResetCompleted`, `UserSessionsRevoked`.

### 2.2 Customers
- **Objetivo**: Administrar el directorio de clientes y su vista consolidada de historial comercial.
- **Funcionalidades**: Listado paginado, búsqueda, ficha integral (datos + cotizaciones + compras), alta asistida, edición, desactivación lógica.
- **Entidades conceptuales**: `Customer`.
- **Operaciones principales**: `ListCustomers`, `GetCustomerById`, `CreateCustomer`, `UpdateCustomer`, `SetCustomerActiveState`.
- **Dependencias**: `Authentication` (cuenta Identity y revocación de tokens al desactivar), `Quotations` y `Sales` (consulta de historial), `Audit Trail`.
- **Permisos necesarios**: `Customers.View`, `Customers.Manage`, o `Administrator`.
- **Eventos / cambios de estado**: `CustomerCreated`, `CustomerDeactivated`.

### 2.3 Employees
- **Objetivo**: Administrar el ciclo de vida laboral de empleados del concesionario.
- **Funcionalidades**: Alta transaccional de empleado, consulta, edición laboral, activación/desactivación con revocación inmediata de sesiones.
- **Entidades conceptuales**: `Employee`.
- **Operaciones principales**: `ListEmployees`, `GetEmployeeById`, `CreateEmployee`, `UpdateEmployee`, `SetEmployeeActiveState`.
- **Dependencias**: `Authentication` (creación de cuenta y revocación de tokens), `Roles & Permissions` (asignación de permisos iniciales), `Audit Trail`.
- **Permisos necesarios**: **Exclusivo `Administrator`**.
- **Eventos / cambios de estado**: `EmployeeCreated`, `EmployeeDeactivated`.

### 2.4 Roles & Permissions (y Gestión de Administradores)
- **Objetivo**: Controlar el catálogo oficial de 9 permisos de `Employee`, su asignación y la gestión segura de cuentas `Administrator`.
- **Funcionalidades**: Listar permisos asignables, actualizar permisos de un empleado, listar/crear/desactivar administradores protegiendo la regla del último administrador activo.
- **Entidades conceptuales**: `ApplicationRole`, `UserPermissionClaim`.
- **Operaciones principales**: `GetAvailablePermissions`, `UpdateEmployeePermissions`, `ListAdministrators`, `CreateAdministrator`, `SetAdministratorActiveState`.
- **Dependencias**: `Authentication`, `Employees`, `Audit Trail`.
- **Permisos necesarios**: **Exclusivo `Administrator`**.
- **Eventos / cambios de estado**: `EmployeePermissionsUpdated`, `AdministratorCreated`, `AdministratorDeactivated`.

### 2.5 Brands & Models
- **Objetivo**: Mantener los catálogos maestros normalizados que describen técnicamente los vehículos.
- **Funcionalidades**: CRUD controlado de `Brand`, `VehicleModel` y `VehicleCategory` con validación de unicidad y protección contra borrado referenciado.
- **Entidades conceptuales**: `Brand`, `VehicleModel`, `VehicleCategory`.
- **Operaciones principales**: `ListBrands`, `CreateBrand`, `UpdateBrand`, `ListModels`, `CreateModel`, `UpdateModel`.
- **Dependencias**: Ninguna de escritura externa; consultado por `Vehicle Inventory`, `Public Catalog` y `Analytics`.
- **Permisos necesarios**: Lectura pública para filtros de catálogo; escritura requiere `Inventory.Manage` o `Administrator`.
- **Eventos / cambios de estado**: `BrandCreated`, `VehicleModelCreated`.

### 2.6 Vehicle Inventory
- **Objetivo**: Controlar cada automóvil físico (`VehicleUnit`) con su `VIN` único, precio en `CRC` (precisión decimal), `RowVersion` y ciclo de estados.
- **Funcionalidades**: Alta de unidad física en estado inicial `Inactive`, consulta administrativa completa (incluyendo `Sold` e `Inactive`), edición con concurrencia optimista, publicación a `Available` verificando ≥ 3 fotografías confirmadas en BD, y reserva estrictamente manual (`Available → Reserved`).
- **Entidades conceptuales**: `VehicleUnit`.
- **Operaciones principales**: `ListInventoryUnits`, `GetUnitById`, `CreateUnit`, `UpdateUnit`, `ChangeUnitStatus`.
- **Dependencias**: `Brands & Models`, `Vehicle Images` (conteo confirmado de ≥ 3 fotografías antes de pasar a `Available`), `Audit Trail`. *(Es invocado internamente por `Sales` para marcar `Sold` o restaurar estado en anulación).*
- **Permisos necesarios**: `Inventory.View`, `Inventory.Manage`, o `Administrator`.
- **Eventos / cambios de estado**: `VehicleUnitCreated`, `VehicleUnitPublished`, `VehicleUnitReservedManually`, `VehicleUnitStatusChanged`.

### 2.7 Vehicle Images
- **Objetivo**: Administrar la galería fotográfica de cada `VehicleUnit` almacenando binarios en Azure Blob Storage y metadatos en SQL Server.
- **Funcionalidades**: Carga validada (al menos 3 fotografías admitidas por unidad), definición de imagen principal única (`IsPrimary`), reordenamiento (`SortOrder`), eliminación coordinada con prevención de huérfanos.
- **Entidades conceptuales**: `VehicleImage`.
- **Operaciones principales**: `ListUnitImages`, `UploadUnitImages`, `SetPrimaryImage`, `ReorderImages`, `DeleteImage`.
- **Dependencias**: `Vehicle Inventory` (existencia de unidad), `IBlobStorageService` (Azure Blob / Azurite).
- **Permisos necesarios**: Lectura pública en catálogo; escritura requiere `VehicleImages.Manage` o `Administrator`.
- **Eventos / cambios de estado**: `VehicleImageUploaded`, `PrimaryImageChanged`, `VehicleImageDeleted`.

### 2.8 Public Catalog & Visits
- **Objetivo**: Servir la experiencia de exploración pública optimizada en solo lectura y registrar visitas deduplicadas a fichas de vehículos.
- **Funcionalidades**: Búsqueda y filtrado paginado de vehículos `Available` y `Reserved`, ficha detallada con galería, registro deduplicado de `VehicleVisit`.
- **Entidades conceptuales**: `VehicleVisit` (y lectura proyectada de `VehicleUnit`, `VehicleModel`, `Brand`, `VehicleImage`).
- **Operaciones principales**: `SearchPublicCatalog`, `GetPublicVehicleDetail`, `RecordVehicleVisit`.
- **Dependencias**: `Vehicle Inventory`, `Brands & Models`, `Vehicle Images` (solo lectura).
- **Permisos necesarios**: Público (Visitante y `Customer`).
- **Eventos / cambios de estado**: `VehicleVisitRecorded`.

### 2.9 Quotations
- **Objetivo**: Gestionar el ciclo de vida de solicitudes de cotización en `CRC` con vigencia estándar de **15 días calendario** (`ValidUntilUtc = CreatedAtUtc + 15 días`), evaluada dinámicamente en consultas y operaciones.
- **Funcionalidades**: Solicitud de cotización sobre unidades `Available`, consulta/cancelación propia del cliente, bandeja operativa filtrable, asignación a empleado, emisión de respuesta comercial en `CRC`, aprobación/rechazo/expiración *(aprobar no reserva automáticamente el vehículo)*.
- **Entidades conceptuales**: `Quotation`.
- **Operaciones principales**: `CreateQuotation`, `ListMyQuotations`, `CancelMyQuotation`, `ListQuotations`, `AssignQuotation`, `RespondQuotation`, `UpdateQuotationStatus`.
- **Dependencias**: `Customers`, `Employees`, `Vehicle Inventory`, `Audit Trail`.
- **Permisos necesarios**: `Customer` (solo propias); `Quotations.View`, `Quotations.Manage`, o `Administrator`.
- **Eventos / cambios de estado**: `QuotationRequested`, `QuotationAssigned`, `QuotationQuoted`, `QuotationApproved`, `QuotationRejected`, `QuotationCancelled`, `QuotationConvertedToSale`.

### 2.10 Sales
- **Objetivo**: Ejecutar ventas transaccionales atómicas evitando doble venta y permitir la anulación controlada exclusiva de `Administrator`.
- **Funcionalidades**: Registro de venta directa o desde cotización aprobada, generación de folio único, consulta de comprobantes, anulación controlada con motivo obligatorio y verificación de compatibilidad al restaurar inventario.
- **Entidades conceptuales**: `Sale`.
- **Operaciones principales**: `CreateSale`, `ListSales`, `GetSaleById`, `CancelSale`.
- **Dependencias**: `Vehicle Inventory`, `Quotations`, `Customers`, `Employees`, `Audit Trail`.
- **Permisos necesarios**: `Sales.View`, `Sales.Create`, o `Administrator`; **`CancelSale` es estrictamente exclusivo de `Administrator`**.
- **Eventos / cambios de estado**: `SaleCompleted`, `SaleCancelled`.

### 2.11 Analytics & Reports
- **Objetivo**: Proveer KPIs del dashboard administrativo (ingresos y ventas en **`CRC`**), rankings independientes (visitas vs. ventas) y reportes comerciales exportables a CSV.
- **Funcionalidades**: Dashboard con 11 indicadores clave, reportes filtrables paginados, exportación CSV sanitizada con fechas en `America/Costa_Rica`.
- **Entidades conceptuales**: Ninguna tabla propia (consultas agregadas de solo lectura sobre `Sales`, `Quotations`, `VehicleUnits`, `VehicleVisits`, `Brands`, `VehicleModels`, `Employees`).
- **Operaciones principales**: `GetDashboardSummary`, `GetSalesTimeSeries`, `GetMostVisitedVehicles`, `GetBestSellingVehicles`, `GetCommercialReport`, `ExportReportCsv`.
- **Dependencias**: Lectura proyectada (`AsNoTracking`) sobre datos de `Sales`, `Quotations`, `Vehicle Inventory`, `Public Catalog & Visits`.
- **Permisos necesarios**: **Exclusivo `Administrator`**.
- **Eventos / cambios de estado**: Ninguno (solo lectura).

### 2.12 Audit Trail
- **Objetivo**: Preservar un historial de operaciones críticas en `AuditLogs` (SQL Server), escrito dentro de la misma transacción de la operación, inmutable desde la aplicación y con permisos de BD restringiendo `UPDATE`/`DELETE` *(reconociendo la limitación técnica frente a privilegios superiores de infraestructura/DBA)*.
- **Funcionalidades**: Registro transaccional de eventos auditables (sin contraseñas, tokens ni secretos) y consulta paginada/filtrable exclusiva para `Administrator`.
- **Entidades conceptuales**: `AuditLog`.
- **Operaciones principales**: `RecordAuditEvent` (uso interno de aplicación), `ListAuditLogs`.
- **Dependencias**: Ninguna de negocio (servicio transversal).
- **Permisos necesarios**: Escritura solo interna del sistema; consulta **exclusiva de `Administrator`**.
- **Eventos / cambios de estado**: Inserción inmutable de `AuditLog`.
