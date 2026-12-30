# Especificación de Requisitos Funcionales y No Funcionales — AutoDealership

## 1. Propósito del documento

Este documento define el análisis funcional completo del sistema web empresarial **AutoDealership**, detallando sus módulos, actores, reglas de negocio, dependencias y requisitos no funcionales. Sirve como línea base para el diseño de casos de uso ([use-cases.md](./use-cases.md)), la arquitectura técnica ([architecture.md](./architecture.md)) y las decisiones arquitectónicas ([technical-decisions.md](./technical-decisions.md)).

---

## 2. Actores del sistema

| Actor | Tipo | Descripción |
|---|---|---|
| **Visitante (No autenticado)** | Externo | Usuario sin sesión iniciada que navega el portal público, consulta el catálogo y visualiza detalles de vehículos. |
| **Customer** | Autenticado | Cliente registrado que administra su perfil, consulta vehículos, solicita cotizaciones y da seguimiento a sus solicitudes. |
| **Employee** | Autenticado | Personal operativo del concesionario que gestiona clientes, inventario, imágenes, cotizaciones y ventas **según los permisos asignados** por un administrador. |
| **Administrator** | Autenticado | Responsable administrativo con control integral sobre usuarios, empleados, administradores, permisos, inventario, cotizaciones, ventas, dashboards y reportes comerciales. |

### Catálogo base de permisos granulares (rol `Employee`)

Los permisos se gestionan mediante *claims* y políticas de autorización sobre ASP.NET Core Identity:

| Código de permiso | Alcance |
|---|---|
| `Customers.View` / `Customers.Manage` | Consultar, crear y editar información de clientes. |
| `Inventory.View` / `Inventory.Manage` | Consultar y administrar catálogo e inventario de vehículos. |
| `VehicleImages.Manage` | Cargar, reordenar, definir imagen principal y eliminar imágenes de vehículos. |
| `Quotations.View` / `Quotations.Manage` | Consultar, asignar, responder y actualizar estado de cotizaciones. |
| `Sales.View` / `Sales.Create` | Consultar y registrar ventas de vehículos disponibles/reservados. |

> **Reglas de exclusividad del rol `Administrator` (no asignables a `Employee`)**:
> - La **anulación de ventas** es exclusiva del rol `Administrator` y **no puede asignarse** como permiso a empleados.
> - La **administración de empleados, administradores, roles y permisos** es exclusiva del rol `Administrator`.
> - El acceso al **dashboard administrativo** y a los **reportes comerciales** es exclusivo del rol `Administrator`.

---

## 3. Análisis funcional por módulo

### 3.1 Portal de clientes

- **Objetivo**: Proveer la experiencia pública y autenticada orientada al cliente para descubrir vehículos, acceder a su cuenta y dar seguimiento a sus cotizaciones.
- **Funcionalidades**:
  - Página de inicio con vehículos destacados y accesos rápidos al catálogo.
  - Navegación responsiva adaptada al estado de sesión (Visitante vs. Customer).
  - Acceso al panel personal del cliente (perfil y mis cotizaciones).
  - Registro silencioso de visitas a fichas de vehículos para analítica comercial (`Vehicle Visits`).
- **Actores involucrados**: Visitante, Customer.
- **Reglas de negocio**:
  - **RN-PC-01**: El portal público muestra vehículos en estado `Available` y `Reserved`. Los vehículos `Reserved` muestran una etiqueta visual **"Reservado"** y **no permiten solicitar cotizaciones** mientras mantengan ese estado. Los vehículos `Sold` e `Inactive` no aparecen disponibles para cotización.
  - **RN-PC-02**: Ningún visitante no autenticado puede enviar una solicitud de cotización sin autenticarse previamente como `Customer`.
  - **RN-PC-03**: Las visitas a vehículos se registran con deduplicación por ventana temporal/sesión para evitar inflación artificial de métricas.
- **Dependencias con otros módulos**: Catálogo de vehículos, Galería de imágenes, Autenticación, Administración de perfiles, Solicitudes de cotización, Dashboard administrativo (consumo de visitas).

---

### 3.2 Autenticación

- **Objetivo**: Garantizar el acceso seguro, verificación de identidad, gestión de sesiones y control de autorización basado en roles y permisos.
- **Funcionalidades**:
  - Registro de cuentas nuevas para clientes (`Customer`).
  - Inicio de sesión con correo electrónico y contraseña.
  - Renovación segura de sesión mediante *Refresh Token* con rotación.
  - Cierre de sesión con revocación del *Refresh Token*.
  - Cambio de contraseña autenticado y recuperación de contraseña segura.
  - Bloqueo temporal de cuenta ante intentos fallidos reiterados (*lockout*).
- **Actores involucrados**: Visitante, Customer, Employee, Administrator.
- **Reglas de negocio**:
  - **RN-AUT-01**: Las contraseñas nunca se almacenan en texto plano; se gestionan exclusivamente mediante el *password hasher* de ASP.NET Core Identity.
  - **RN-AUT-02**: El correo electrónico es único en todo el sistema (insensible a mayúsculas/minúsculas).
  - **RN-AUT-03**: El autorregistro público asigna exclusivamente el rol `Customer`. Las cuentas `Employee` y `Administrator` solo pueden ser creadas por un `Administrator`.
  - **RN-AUT-04**: Un usuario desactivado (`IsActive = false`) no puede iniciar sesión ni renovar tokens activos.
  - **RN-AUT-05**: Cada uso de un *Refresh Token* invalida el anterior (rotación); la reutilización de un token revocado o ya reemplazado revoca toda la familia de sesiones del usuario. El *Access Token* se mantiene exclusivamente en memoria (nunca en `localStorage`), el *Refresh Token* reside únicamente en una cookie `HttpOnly` y las peticiones autenticadas por cookie exigen protección CSRF (*Double-Submit Cookie* + validación de `Origin`).
- **Dependencias con otros módulos**: Administración de perfiles, Gestión de clientes, Gestión de empleados, Gestión de administradores.

---

### 3.3 Administración de perfiles

- **Objetivo**: Permitir a los usuarios autenticados consultar y actualizar su información personal y credenciales de forma segura.
- **Funcionalidades**:
  - Visualización de datos personales y rol/estado de la cuenta.
  - Edición de datos de perfil (nombre, apellidos, teléfono, dirección para `Customer`).
  - Cambio de contraseña validando la contraseña actual.
- **Actores involucrados**: Customer, Employee, Administrator.
- **Reglas de negocio**:
  - **RN-PRF-01**: Un usuario solo puede modificar su propio perfil desde este módulo.
  - **RN-PRF-02**: Ningún usuario puede autoasignarse roles ni permisos mediante la edición de perfil.
  - **RN-PRF-03**: Los datos de cuenta (correo, contraseña) se mantienen en Identity y los atributos de negocio en el perfil de dominio (`Customer` o `Employee`) sin duplicar información (3FN).
- **Dependencias con otros módulos**: Autenticación, Gestión de clientes, Gestión de empleados.

---

### 3.4 Catálogo de vehículos

- **Objetivo**: Permitir la exploración, búsqueda, filtrado y consulta detallada de los automóviles ofertados por el concesionario.
- **Funcionalidades**:
  - Listado paginado y ordenable de vehículos (por precio, año, kilometraje, más recientes).
  - Búsqueda por texto y filtros combinables (marca, modelo, categoría, año, rango de precio, transmisión, tipo de combustible, condición nuevo/usado).
  - Vista de detalle técnico completo del vehículo (especificaciones, precio, disponibilidad y galería).
  - Registro de visita al consultar el detalle de un vehículo.
- **Actores involucrados**: Visitante, Customer, Employee, Administrator.
- **Reglas de negocio**:
  - **RN-CAT-01**: Los datos técnicos normalizados (marca, modelo, categoría, combustible, transmisión) provienen de catálogos relacionales sin texto libre duplicado.
  - **RN-CAT-02**: El catálogo público muestra vehículos `Available` y `Reserved` (estos últimos etiquetados como `"Reservado"` y sin opción de cotización); los vehículos `Sold` e `Inactive` no se muestran como disponibles para cotización.
  - **RN-CAT-03**: El listado siempre devuelve paginación controlada con un límite máximo de elementos por página para proteger el rendimiento.
- **Dependencias con otros módulos**: Gestión de inventario, Galería de imágenes, Portal de clientes, Solicitudes de cotización, Dashboard administrativo (`Vehicle Visits`).

---

### 3.5 Galería de imágenes

- **Objetivo**: Administrar y servir eficientemente las fotografías de los vehículos utilizando almacenamiento de objetos externo.
- **Funcionalidades**:
  - Carga de una o múltiples imágenes por vehículo.
  - Designación de imagen principal (*cover*) y ordenamiento de visualización (`SortOrder`).
  - Eliminación de imágenes (borrado coordinado en Azure Blob Storage y metadatos en SQL Server).
  - Visualización de galería interactiva en el detalle del vehículo.
- **Actores involucrados**: Visitante (lectura), Customer (lectura), Employee (con permiso `VehicleImages.Manage`), Administrator.
- **Reglas de negocio**:
  - **RN-IMG-01**: Prohibido almacenar contenido binario de imágenes en SQL Server; en BD solo se guardan referencias y metadatos (`BlobName`, `BlobUrl`, `ContentType`, `SizeBytes`, `IsPrimary`, `SortOrder`, `UploadedAtUtc`).
  - **RN-IMG-02**: Solo se aceptan formatos de imagen permitidos (`image/jpeg`, `image/png`, `image/webp`) validando tanto extensión/MIME como firma de archivo (*magic bytes*) y tamaño máximo configurable (ej. 5 MB por archivo).
  - **RN-IMG-03**: Un vehículo puede tener como máximo una imagen marcada con `IsPrimary = true` (garantizado a nivel de aplicación e índice único filtrado en SQL Server).
  - **RN-IMG-04**: Existe un límite máximo configurable de imágenes por vehículo (ej. 15 imágenes).
- **Dependencias con otros módulos**: Gestión de inventario, Catálogo de vehículos, Azure Blob Storage.

---

### 3.6 Solicitudes de cotización

- **Objetivo**: Gestionar el ciclo de vida completo de una solicitud de cotización desde que el cliente muestra interés hasta su respuesta comercial o conversión en venta.
- **Funcionalidades**:
  - Creación de solicitud de cotización por parte de un `Customer` sobre un vehículo disponible (comentarios, preferencia de contacto, método de pago estimado/financiamiento).
  - Consulta del historial y estado de cotizaciones propias por parte del cliente.
  - Bandeja operativa de cotizaciones para empleados y administradores (filtros por estado, fecha, empleado asignado, cliente).
  - Asignación de cotización a un empleado.
  - Emisión de respuesta comercial (precio cotizado, descuento autorizado, notas comerciales, fecha de vigencia).
  - Actualización de estado (`Pending` → `InReview` → `Quoted` → `Approved` / `Rejected` / `Expired` / `Cancelled` / `ConvertedToSale`).
- **Actores involucrados**: Customer, Employee (con permisos `Quotations.View` / `Quotations.Manage`), Administrator.
- **Reglas de negocio**:
  - **RN-COT-01**: Solo se pueden solicitar cotizaciones sobre vehículos en estado `Available`.
  - **RN-COT-02**: Un cliente no puede tener más de una cotización activa (`Pending`, `InReview` o `Quoted`) simultánea para la misma unidad de vehículo.
  - **RN-COT-03**: Un cliente solo puede consultar o cancelar sus propias cotizaciones.
  - **RN-COT-04**: Las cotizaciones emitidas tienen una fecha de expiración (`ValidUntilUtc`); una cotización expirada no puede convertirse directamente en venta sin revalidación.
  - **RN-COT-05**: Si el vehículo asociado se vende a otro cliente, las demás cotizaciones abiertas sobre esa unidad pasan automáticamente a `Cancelled` o `Expired` dentro de la transacción de venta (o se notifican como no disponibles).
- **Dependencias con otros módulos**: Catálogo de vehículos, Gestión de inventario, Gestión de clientes, Gestión de empleados, Registro de ventas.

---

### 3.7 Gestión de clientes

- **Objetivo**: Permitir al personal autorizado administrar el directorio de clientes del concesionario y consultar su historial comercial.
- **Funcionalidades**:
  - Listado paginado y búsqueda de clientes (por nombre, correo, teléfono, documento de identificación si aplica).
  - Consulta de ficha integral del cliente (datos de perfil, cotizaciones realizadas, compras concretadas).
  - Alta asistida de clientes (para clientes presenciales en sala de ventas) y actualización de datos de contacto.
  - Activación o desactivación de cuentas de cliente (administrativo/permiso elevado).
- **Actores involucrados**: Employee (con permisos `Customers.View` / `Customers.Manage`), Administrator.
- **Reglas de negocio**:
  - **RN-CLI-01**: No se permite eliminar físicamente un cliente que posea cotizaciones o ventas históricas; se aplica desactivación lógica para preservar integridad referencial y trazabilidad comercial.
  - **RN-CLI-02**: Los empleados no pueden modificar roles ni permisos desde la ficha del cliente.
  - **RN-CLI-03**: El correo electrónico y número de documento (si se captura) deben ser únicos.
- **Dependencias con otros módulos**: Autenticación, Administración de perfiles, Solicitudes de cotización, Registro de ventas.

---

### 3.8 Gestión de empleados

- **Objetivo**: Administrar el ciclo de vida de los empleados del concesionario y sus permisos operativos granulares.
- **Funcionalidades**:
  - Alta de nuevos empleados (creación de cuenta Identity con rol `Employee` + registro en tabla `Employees` con código de empleado, cargo y fecha de ingreso).
  - Edición de datos laborales y estado operativo (`IsActive`).
  - Asignación y revocación de permisos granulares por empleado.
  - Consulta de actividad operativa (cotizaciones atendidas y ventas registradas).
- **Actores involucrados**: Administrator (gestión completa), Employee (solo consulta de sus propios datos en perfil).
- **Reglas de negocio**:
  - **RN-EMP-01**: Exclusivo del rol `Administrator`.
  - **RN-EMP-02**: Al desactivar un empleado, se revocan sus *Refresh Tokens* activos inmediatamente para impedir acceso posterior.
  - **RN-EMP-03**: No se elimina físicamente un empleado con cotizaciones o ventas asociadas; se aplica desactivación lógica.
  - **RN-EMP-04**: Los cambios en permisos de un empleado quedan auditados y surten efecto en la siguiente renovación de token o verificación de sesión.
- **Dependencias con otros módulos**: Autenticación, Gestión de administradores, Solicitudes de cotización, Registro de ventas.

---

### 3.9 Gestión de administradores

- **Objetivo**: Controlar la creación, mantenimiento y auditoría de las cuentas con privilegios máximos en la plataforma.
- **Funcionalidades**:
  - Listado de administradores activos e inactivos.
  - Creación de nuevas cuentas de `Administrator`.
  - Desactivación/reactivación de cuentas de administrador.
  - Auditoría de acciones críticas administrativas (cambios de permisos, creación/desactivación de usuarios privilegiados).
- **Actores involucrados**: Administrator.
- **Reglas de negocio**:
  - **RN-ADM-01**: El sistema debe garantizar que siempre exista al menos un `Administrator` activo; no se permite desactivar ni degradar al último administrador activo.
  - **RN-ADM-02**: Un administrador no puede desactivarse a sí mismo accidentalmente.
  - **RN-ADM-03**: El primer administrador inicial se aprovisiona mediante un proceso seguro de *seeding* controlado por configuración/entorno (sin credenciales fijas en el repositorio).
- **Dependencias con otros módulos**: Autenticación, Gestión de empleados.

---

### 3.10 Gestión de inventario

- **Objetivo**: Controlar con exactitud los catálogos maestros de vehículos y cada unidad física disponible, reservada, vendida o inactiva en el concesionario.
- **Funcionalidades**:
  - Administración de catálogos maestros normalizados (Marcas, Modelos, Categorías, Tipos de combustible, Transmisiones).
  - Registro de unidades físicas de vehículos (VIN único, año, versión, color, kilometraje, precio de lista, condición, descripción).
  - Edición de atributos y precios de unidades no vendidas.
  - Cambio controlado de estado (`Available`, `Reserved`, `Inactive`; el paso a `Sold` ocurre únicamente mediante el módulo de Registro de ventas).
  - Control de concurrencia optimista ante ediciones simultáneas.
- **Actores involucrados**: Employee (con permisos `Inventory.View` / `Inventory.Manage`), Administrator.
- **Reglas de negocio**:
  - **RN-INV-01**: El modelo de vehículos separa explícitamente `Brand` → `VehicleModel` → `VehicleUnit`. Cada `VehicleUnit` representa un automóvil físico único con `VIN` irrepetible, kilometraje, precio de lista, estado y galería fotográfica propia.
  - **RN-INV-02**: El precio de lista debe ser estrictamente mayor a 0; el kilometraje no puede ser negativo.
  - **RN-INV-03**: No se permite cambiar manualmente una unidad a estado `Sold` desde inventario; debe ejecutarse obligatoriamente a través de una transacción en el módulo de Ventas.
  - **RN-INV-04**: Una unidad en estado `Sold` es inmutable en sus atributos comerciales y no puede eliminarse.
  - **RN-INV-05**: Para publicar un vehículo como `Available` en el catálogo público, se recomienda (o exige) contar con información técnica completa.
- **Dependencias con otros módulos**: Catálogo de vehículos, Galería de imágenes, Solicitudes de cotización, Registro de ventas.

---

### 3.11 Registro de ventas

- **Objetivo**: Formalizar y registrar transacciones comerciales de venta de vehículos garantizando atomicidad, consistencia de inventario y trazabilidad financiera.
- **Funcionalidades**:
  - Registro de venta vinculada a una cotización aprobada o venta directa (cliente + unidad de vehículo + empleado vendedor).
  - Cálculo y registro de precio final, descuento aplicado, método de pago y fecha de venta.
  - Generación de número de comprobante/folio único de venta.
  - Consulta de historial de ventas (con filtros por fecha, empleado, cliente, vehículo).
  - Anulación controlada de venta (exclusiva de `Administrator`, con motivo obligatorio y registro de auditoría).
- **Actores involucrados**: Employee (con permisos `Sales.View` / `Sales.Create`), Administrator.
- **Reglas de negocio**:
  - **RN-VEN-01**: Toda venta debe ejecutarse dentro de una **transacción de base de datos atómica**:
    1. Verificar que la unidad de vehículo esté en estado `Available` o `Reserved` (validando `RowVersion`).
    2. Crear el registro de `Sale`.
    3. Actualizar el estado del vehículo a `Sold`.
    4. Si proviene de una cotización, actualizar su estado a `ConvertedToSale`.
    5. Actualizar a `Cancelled` las demás cotizaciones abiertas para la misma unidad.
  - **RN-VEN-02**: Una unidad de vehículo solo puede tener una venta activa (`Completed`) en toda su historia (integridad garantizada en aplicación e índice único filtrado en SQL Server).
  - **RN-VEN-03**: El precio final de venta debe ser mayor a 0 y los descuentos no pueden superar el precio de lista.
  - **RN-VEN-04**: La anulación de una venta es una operación **estrictamente exclusiva del rol `Administrator`** (no es un permiso asignable a empleados). Exige motivo obligatorio, registra fecha (UTC) y administrador responsable, conserva el registro original e historial de cambios (sin eliminación física), impide anulaciones duplicadas y actualiza el inventario de forma transaccional cuando corresponda.
- **Dependencias con otros módulos**: Gestión de inventario, Solicitudes de cotización, Gestión de clientes, Gestión de empleados, Dashboard administrativo, Reportes comerciales.

---

### 3.12 Dashboard administrativo

- **Objetivo**: Ofrecer a los administradores una vista ejecutiva en tiempo real (o casi real) del desempeño comercial y operativo del concesionario mediante visualizaciones interactivas (Recharts).
- **Funcionalidades**:
  - Tarjetas KPI: ingresos totales del período, unidades vendidas, ticket promedio, cotizaciones activas, tasa de conversión (cotizaciones → ventas) e inventario disponible.
  - Gráficos interactivos:
    - Evolución de ventas e ingresos por mes/período.
    - Vehículos más visitados (`Vehicle Visits`) vs. más cotizados.
    - Distribución de ventas por marca/categoría.
    - Desempeño comercial por empleado.
  - Filtros globales por rango de fechas.
- **Actores involucrados**: Administrator.
- **Reglas de negocio**:
  - **RN-DSH-01**: Acceso estrictamente restringido al rol `Administrator`.
  - **RN-DSH-02**: Los KPIs de ingresos y unidades vendidas contabilizan únicamente ventas en estado `Completed`.
  - **RN-DSH-03**: Las consultas de analítica deben ejecutarse en modo solo lectura (`AsNoTracking`) y agregadas directamente en SQL Server para evitar cargar grandes volúmenes de entidades en memoria.
- **Dependencias con otros módulos**: Registro de ventas, Solicitudes de cotización, Gestión de inventario, Catálogo de vehículos (`Vehicle Visits`), Gestión de empleados.

---

### 3.13 Reportes comerciales

- **Objetivo**: Proveer reportes tabulares detallados, filtrables y exportables para análisis comercial, control de inventario y auditoría operativa.
- **Funcionalidades**:
  - Reporte de ventas por período, marca, modelo y vendedor.
  - Reporte de embudo de cotizaciones (pendientes, respondidas, convertidas, rechazadas/expiradas y tiempo promedio de atención).
  - Reporte de rotación y antigüedad de inventario (días en inventario por unidad).
  - Reporte de vehículos con mayor tráfico (`Vehicle Visits`) y baja conversión.
  - Exportación de resultados en formato CSV (con posibilidad futura de PDF/Excel).
- **Actores involucrados**: Administrator.
- **Reglas de negocio**:
  - **RN-REP-01**: Acceso restringido al rol `Administrator`.
  - **RN-REP-02**: Todo reporte exige un rango de fechas o límite de paginación para evitar consultas sin acotar.
  - **RN-REP-03**: Las exportaciones deben protegerse contra inyección de fórmulas CSV (*CSV formula injection*).
- **Dependencias con otros módulos**: Registro de ventas, Solicitudes de cotización, Gestión de inventario, Catálogo de vehículos (`Vehicle Visits`), Gestión de clientes, Gestión de empleados.

---

## 4. Requisitos no funcionales (RNF)

| Categoría | Requisito |
|---|---|
| **Seguridad** | HTTPS obligatorio; contraseñas hasheadas con ASP.NET Core Identity; tokens JWT de corta duración + Refresh Tokens en cookies `HttpOnly`, `Secure`, `SameSite`; protección contra SQL Injection (EF Core parametrizado), XSS, CORS restrictivo y validación estricta de entradas con FluentValidation. Cero secretos en repositorio. |
| **Integridad de datos** | Modelo relacional normalizado hasta 3FN en SQL Server; separación `Brand` → `VehicleModel` → `VehicleUnit`; claves foráneas con reglas de borrado explícitas (`Restrict` en historiales comerciales); concurrencia optimista (`RowVersion`) en entidades críticas; transacciones explícitas ejecutadas mediante la estrategia de ejecución de EF Core (`EnableRetryOnFailure`); todas las fechas almacenadas en **UTC** y presentadas en **`America/Costa_Rica`**. |
| **Mantenibilidad** | Monolito modular con separación estricta entre `Domain`, `Application`, `Infrastructure` y `Api`; patrón MVP en frontend; principios SOLID; DTOs dedicados sin exponer entidades de dominio. |
| **Rendimiento** | Paginación obligatoria en listados; proyecciones directas a DTO con `AsNoTracking()` en consultas; índices en columnas de filtrado frecuente (`VIN`, `Status`, `CreatedAtUtc`, `VehicleUnitId`, `CustomerId`); imágenes servidas desde Azure Blob Storage. |
| **Testabilidad** | Cobertura de pruebas unitarias (xUnit y Vitest), pruebas de integración de API/persistencia (xUnit) y flujos E2E críticos (Playwright). Datos de prueba estrictamente sintéticos. |
| **Experiencia de usuario** | Interfaz responsiva (escritorio y móvil) construida con Tailwind CSS y shadcn/ui; estados de carga, vacíos y error claros; retroalimentación inmediata de validaciones. |
