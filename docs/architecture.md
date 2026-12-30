# Arquitectura Técnica — AutoDealership

## 1. Visión general de la arquitectura

**AutoDealership** se diseña como un **Monolito Modular** con **Arquitectura por Capas** en el backend y **arquitectura modular basada en MVP (Model-View-Presenter)** en el frontend.

### Stack tecnológico

| Capa | Tecnología |
|---|---|
| **Frontend (SPA)** | React, TypeScript, Vite, Tailwind CSS, shadcn/ui, Recharts |
| **Backend (Web API)** | C#, ASP.NET Core 10 Web API, Entity Framework Core, ASP.NET Core Identity, FluentValidation |
| **Base de datos** | Microsoft SQL Server (modelo relacional normalizado hasta 3FN) |
| **Almacenamiento de archivos** | Azure Blob Storage (Azurite como emulador local en desarrollo) |
| **Pruebas** | xUnit (Backend), Vitest (Frontend), Playwright (E2E) |

---

## 2. Diagrama de arquitectura general

```mermaid
flowchart TB
    subgraph Client["Cliente Web (Navegador)"]
        subgraph Frontend["Frontend SPA (React + TypeScript + Vite)"]
            Views["Views (Componentes React + Tailwind + shadcn/ui + Recharts)"]
            Presenters["Presenters (Lógica de presentación y estado UI)"]
            Models["Models / API Clients (DTOs + Servicios HTTP)"]
            Views <--> Presenters
            Presenters <--> Models
        end
    end

    subgraph Backend["Backend — Monolito Modular (ASP.NET Core 10 Web API)"]
        API["Capa API (Controllers, Middlewares, Auth Policies, OpenAPI)"]
        App["Capa Application (Casos de uso por módulo, DTOs, FluentValidation, Interfaces)"]
        Domain["Capa Domain (Entidades, Value Objects, Enums, Reglas de dominio)"]
        Infra["Capa Infrastructure (EF Core DbContext, Identity, Repositories, Blob Storage Service)"]

        API --> App
        App --> Domain
        Infra --> App
        Infra --> Domain
        API -.->|"Registro de DI"| Infra
    end

    subgraph External["Servicios de Datos y Almacenamiento"]
        SQL["Microsoft SQL Server (Datos relacionales 3FN + Metadatos de imágenes)"]
        Blob["Azure Blob Storage (Imágenes binarias de vehículos)"]
    end

    Models <-->|"HTTPS / REST JSON (DTOs + JWT + Refresh Cookie)"| API
    Infra <-->|"EF Core + Transacciones"| SQL
    Infra <-->|"Azure.Storage.Blobs SDK"| Blob
    Views -.->|"Descarga directa de imágenes vía URL"| Blob
```

---

## 3. Diseño del Backend: Monolito Modular por Capas

### 3.1 Responsabilidades por capa

1. **`AutoDealership.Domain`** (sin dependencias externas):
   - Entidades de dominio (`Customer`, `Employee`, `Brand`, `VehicleModel`, `VehicleUnit`, `VehicleImage`, `VehicleVisit`, `Quotation`, `Sale`, etc.).
   - Enumeraciones de estado (`VehicleUnitStatus`, `QuotationStatus`, `SaleStatus`, `FuelType`, `TransmissionType`).
   - Reglas de invariantes y transiciones de estado encapsuladas en las propias entidades (evitando modelos anémicos donde haya reglas críticas, como cambio de estado de vehículo o cotización).
   - Excepciones de dominio e interfaces base.

2. **`AutoDealership.Application`** (depende únicamente de `Domain`):
   - Casos de uso / Servicios de aplicación organizados por módulo funcional (`Authentication`, `UsersAndRoles`, `Customers`, `Employees`, `VehicleCatalog`, `VehicleInventory`, `VehicleImages`, `VehicleVisits`, `Quotations`, `Sales`, `Analytics`, `Administration`).
   - DTOs de entrada (Requests/Commands) y salida (Responses).
   - Validadores de **FluentValidation** para cada contrato de entrada.
   - Interfaces de infraestructura (`IUnitOfWork`, repositorios específicos donde aporten abstracción real, `IBlobStorageService`, `ITokenService`, `ICurrentUserService`, `IDateTimeProvider`).

3. **`AutoDealership.Infrastructure`** (depende de `Application` y `Domain`):
   - `AppDbContext` de Entity Framework Core + configuraciones Fluent API por entidad + migraciones.
   - ASP.NET Core Identity (`ApplicationUser`, `ApplicationRole`, manejo de *claims* de permisos, persistencia de `RefreshToken`).
   - Implementación de repositorios y `UnitOfWork` con soporte para transacciones explícitas.
   - Implementación de `AzureBlobStorageService` usando `Azure.Storage.Blobs` (compatible con Azure en nube y Azurite en local).

4. **`AutoDealership.Api`** (capa de entrada y composición):
   - Controladores REST finos agrupados por módulo (sin lógica de negocio).
   - Middlewares transversales: manejo global de excepciones (`ProblemDetails` RFC 7807), logging estructurado, CORS, encabezados de seguridad.
   - Configuración de autenticación JWT + cookies de refresh y políticas de autorización basadas en roles y permisos.
   - Documentación OpenAPI / Swagger y *Health Checks*.

### 3.2 Comunicación entre módulos dentro del monolito

- Los módulos se comunican **en proceso** mediante interfaces de la capa `Application` (nunca accediendo directamente a detalles internos de otro módulo ni duplicando lógica de negocio).
- Las operaciones que involucran múltiples agregados (por ejemplo, `Sales` actualizando `VehicleInventory` y `Quotations`) coordinan los cambios dentro de una **única transacción** gestionada mediante `IUnitOfWork` / `IDbContextTransaction`.

---

## 4. Diseño del Frontend: React + TypeScript con patrón MVP

Para mantener las entidades/modelos desacoplados de los componentes visuales y facilitar pruebas unitarias con Vitest, cada módulo funcional del frontend se divide en:

- **Model (`model/`)**:
  - Tipos/DTOs alineados al contrato de la API.
  - Servicios HTTP específicos del módulo (usando un cliente HTTP central con interceptores para adjuntar el `Access Token` y gestionar la renovación automática con `Refresh Token`).
- **Presenter (`presenter/`)**:
  - Encapsula la lógica de presentación, validaciones de formulario, transformación de datos para la vista, manejo de estados (`loading`, `error`, `data`) y orquestación de llamadas al `Model`.
  - Se implementa como módulos/hooks desacoplados y fácilmente testeables en aislamiento con Vitest.
- **View (`view/`)**:
  - Componentes React puros y declarativos construidos con **Tailwind CSS**, **shadcn/ui** y **Recharts** (en el módulo de analítica).
  - No realizan llamadas HTTP directas ni contienen reglas de negocio; solo renderizan el estado provisto por el Presenter y delegan eventos de usuario.

---

## 5. Diseño de Persistencia, Concurrencia y Entorno Local

### 5.1 Modelo relacional (SQL Server — 3FN)
- **Separación de identidad y perfil**: `AspNetUsers` (Identity) almacena credenciales y seguridad; `Customers` y `Employees` referencian `UserId` (relación 1:1) sin duplicar correo ni contraseña.
- **Modelo de vehículos (`Brand` → `VehicleModel` → `VehicleUnit`)**:
  - `Brand`: marca normalizada del fabricante.
  - `VehicleModel`: modelo técnico asociado a una marca y categoría.
  - `VehicleUnit`: representa cada automóvil físico individual con `VIN` único, kilometraje, precio de lista, estado (`Available`, `Reserved`, `Sold`, `Inactive`) y fotografías propias.
- **Metadatos de imágenes**: `VehicleImages` almacena únicamente `BlobName`, `BlobUrl`, `ContentType`, `SizeBytes`, `IsPrimary`, `SortOrder` y `VehicleUnitId` (con índice único filtrado para garantizar una sola imagen principal por vehículo).
- **Fechas y zona horaria**: todas las fechas se almacenan en **UTC** en SQL Server y se formatean en **`America/Costa_Rica`** en la interfaz de usuario.
- **Integridad referencial**: uso de `ON DELETE RESTRICT` en relaciones con `Quotations` y `Sales` para impedir borrados que corrompan el historial comercial.

### 5.2 Concurrencia optimista, `EnableRetryOnFailure` y migraciones
- **Concurrencia optimista**: columna `RowVersion` (`rowversion`/`timestamp`) en `VehicleUnits` y `Quotations`.
- **Ventas concurrentes**: toda operación de venta se ejecuta dentro de una transacción atómica que verifica el estado y `RowVersion` de `VehicleUnit`, impidiendo que dos empleados vendan simultáneamente el mismo vehículo.
- **Estrategia de ejecución de EF Core**: `AppDbContext` habilita `EnableRetryOnFailure()`. Por compatibilidad con EF Core, **todas las transacciones explícitas** deben ejecutarse mediante `dbContext.Database.CreateExecutionStrategy().ExecuteAsync(...)`.
- **Migraciones controladas**: la API **nunca** ejecuta `Database.Migrate()` automáticamente al iniciar; las migraciones se aplican exclusivamente mediante comandos explícitos (`dotnet ef database update` o scripts SQL versionados).

### 5.3 Seguridad de sesiones, CSRF y Cookies (desarrollo vs. producción)
- **Access Token**: JWT de corta duración mantenido únicamente en memoria en el frontend (nunca en `localStorage`).
- **Renovación al recargar la página (*silent refresh*)**: al recargar el navegador, la SPA solicita un nuevo Access Token mediante `POST /api/auth/refresh` enviando la cookie `HttpOnly` (`credentials: 'include'`) y el encabezado CSRF `X-XSRF-TOKEN`.
- **Protección CSRF (*Double-Submit Cookie* + validación de origen)**:
  - El servidor emite una cookie `XSRF-TOKEN` (`HttpOnly = false`) junto con la sesión o vía endpoint de token CSRF.
  - El frontend lee la cookie y envía su valor en el encabezado `X-XSRF-TOKEN`.
  - El backend valida en tiempo constante (`CryptographicOperations.FixedTimeEquals`) que cookie y encabezado coincidan y valida el encabezado `Origin` (o `Referer`) contra `Cors:AllowedOrigins`.
- **Rotación y detección de reutilización**: cada renovación invalida el Refresh Token previo (guardado como hash con `FamilyId` y `ReplacedByTokenHash`). Si se reutiliza un token revocado/reemplazado, se revoca toda la familia de tokens.
- **Revocación y cierre de sesión**: `logout` revoca el Refresh Token activo y elimina las cookies; desactivar un usuario revoca todas sus sesiones activas.
- **Coherencia de cookies locales (`localhost`) y `SameSite`**:
  - En desarrollo local, tanto frontend (`http://localhost:5173`) como backend (`http://localhost:5000`) utilizan el mismo host **`localhost`**. Para navegadores modernos, distintos puertos en `localhost` son **diferentes orígenes** (por lo que se requiere CORS explícito con `AllowCredentials`, nunca `AllowAnyOrigin`), pero pertenecen al **mismo sitio (*same-site*)**, por lo que `SameSite=Lax` o `SameSite=Strict` permiten enviar la cookie `HttpOnly` de forma consistente.
  - En desarrollo local sobre HTTP: `HttpOnly = true`, `SameSite = Lax`, `Secure = false` (controlado por `AuthCookies:Secure`).
  - En producción (HTTPS obligatorio): `HttpOnly = true`, `SameSite = Strict`, `Secure = true`, `Path = /api/auth`.

### 5.4 Docker Compose, Azurite y Health Checks
- **Red interna vs. navegador**:
  - Navegador → Backend: `http://localhost:5000` (`VITE_API_BASE_URL`).
  - Contenedor `backend` → `sqlserver:1433` y `http://azurite:10000/devstoreaccount1`.
  - `BlobStorage:PublicBaseUrl` expone la base accesible desde el navegador (`http://localhost:10000/devstoreaccount1`).
- **Azurite**: persiste datos en el volumen `azurite-data:/data`. El contenedor de blobs `vehicle-images` se crea de forma idempotente en desarrollo (`CreateIfNotExistsAsync`) al operar con `AzureBlobStorageService`.
- **Health Checks definitivos**:
  - `GET /health/live`: liveness puro de la API (sin dependencias externas).
  - `GET /health/ready`: readiness verificando SQL Server y Azurite/Blob Storage.
- **Pruebas de integración**: en Etapa 0 se validan los endpoints de salud, CORS, CSRF y manejo global de errores mediante sustituciones controladas sin SQL Server externo; a partir de la Etapa 1/2 se incorporarán pruebas de integración reales contra instancias SQL Server y Azurite (Docker/Testcontainers).

---

## 6. Flujos críticos del sistema (Diagramas Mermaid)

### 6.1 Flujo de autenticación y renovación de sesión

```mermaid
sequenceDiagram
    actor User as Usuario
    participant FE as Frontend (Presenter / HTTP Client)
    participant API as ASP.NET Core API (AuthController)
    participant App as AuthService (Application)
    participant Id as ASP.NET Core Identity / SQL Server

    User->>FE: Ingresa email y contraseña
    FE->>API: POST /api/auth/login (LoginRequestDto)
    API->>App: LoginAsync(dto)
    App->>Id: Validar usuario, lockout, IsActive y password hash
    alt Credenciales válidas
        App->>Id: Obtener roles y claims de permisos
        App->>Id: Persistir nuevo RefreshToken (hash)
        App-->>API: AccessToken (JWT) + RefreshToken
        API-->>FE: 200 OK (AccessToken en JSON + RefreshToken en Cookie HttpOnly)
        FE-->>User: Acceso concedido según rol/permisos
    else Credenciales inválidas o cuenta bloqueada
        App-->>API: Error de autenticación
        API-->>FE: 401 Unauthorized / 403 Forbidden (ProblemDetails)
        FE-->>User: Muestra mensaje de error
    end

    Note over FE,API: Renovación transparente al expirar AccessToken
    FE->>API: POST /api/auth/refresh (Cookie HttpOnly automática)
    API->>App: RefreshAsync(refreshToken)
    App->>Id: Validar hash, expiración y revocación
    App->>Id: Revocar token anterior y emitir nuevo (rotación)
    API-->>FE: 200 OK (Nuevo AccessToken + Nueva Cookie HttpOnly)
```

---

### 6.2 Flujo de solicitud y atención de cotización

```mermaid
sequenceDiagram
    actor Customer as Customer
    actor Employee as Employee (Quotations.Manage)
    participant FE as Frontend SPA
    participant API as QuotationsController
    participant App as QuotationService
    participant DB as SQL Server

    Customer->>FE: Selecciona vehículo y solicita cotización
    FE->>API: POST /api/quotations (CreateQuotationDto)
    API->>App: CreateQuotationAsync(customerId, dto)
    App->>DB: Verificar VehicleUnit = Available y sin cotización activa duplicada
    alt Validación exitosa
        App->>DB: Insertar Quotation (Status = Pending, ListPriceSnapshot)
        API-->>FE: 201 Created (QuotationDto)
        FE-->>Customer: Confirmación con folio de cotización
    else Vehículo no disponible o duplicada
        API-->>FE: 409 Conflict (ProblemDetails)
        FE-->>Customer: Notifica motivo
    end

    Note over Employee,DB: Atención comercial por empleado
    Employee->>FE: Abre cotización y envía oferta (precio, descuento, vigencia)
    FE->>API: PUT /api/quotations/{id}/respond (RespondQuotationDto)
    API->>App: RespondQuotationAsync(employeeId, id, dto)
    App->>DB: Validar permisos, estado válido y vigencia
    App->>DB: Actualizar Quotation (Status = Quoted, QuotedPrice, ValidUntilUtc)
    API-->>FE: 200 OK (QuotationDto)
    FE-->>Employee: Cotización actualizada y visible para el cliente
```

---

### 6.3 Flujo transaccional de registro de venta

```mermaid
sequenceDiagram
    actor Employee as Employee (Sales.Create)
    participant FE as Frontend SPA
    participant API as SalesController
    participant App as SaleService
    participant DB as SQL Server

    Employee->>FE: Registra venta (cliente, vehículo, cotización opcional, pago)
    FE->>API: POST /api/sales (CreateSaleDto)
    API->>App: CreateSaleAsync(employeeId, dto)
    App->>DB: BEGIN TRANSACTION
    App->>DB: Leer VehicleUnit (verificar Status Available/Reserved y RowVersion)
    alt Vehículo disponible y sin conflicto de concurrencia
        App->>DB: Insertar Sale (Folio único, FinalPrice, Status = Completed)
        App->>DB: Actualizar VehicleUnit (Status = Sold)
        opt Venta originada en cotización
            App->>DB: Actualizar Quotation origen (Status = ConvertedToSale)
        end
        App->>DB: Cancelar otras cotizaciones abiertas de la misma VehicleUnit
        App->>DB: COMMIT TRANSACTION
        API-->>FE: 201 Created (SaleDto)
        FE-->>Employee: Venta confirmada con comprobante
    else Vehículo ya vendido o DbUpdateConcurrencyException
        App->>DB: ROLLBACK TRANSACTION
        API-->>FE: 409 Conflict (ProblemDetails)
        FE-->>Employee: Alerta de conflicto de inventario
    end
```

---

### 6.4 Flujo de carga de imágenes a Azure Blob Storage

```mermaid
sequenceDiagram
    actor Staff as Employee (VehicleImages.Manage) / Admin
    participant FE as Frontend SPA
    participant API as VehicleImagesController
    participant App as VehicleImageService
    participant Blob as Azure Blob Storage
    participant DB as SQL Server

    Staff->>FE: Selecciona imagen(es) del vehículo
    FE->>API: POST /api/vehicles/{vehicleId}/images (multipart/form-data)
    API->>App: UploadImageAsync(vehicleId, fileStream, metadata)
    App->>DB: Verificar existencia de VehicleUnit y límite de imágenes
    App->>App: Validar MIME, extensión, magic bytes y tamaño máximo
    App->>Blob: Subir archivo con BlobName único (GUID)
    Blob-->>App: Confirmación + URI del blob
    App->>DB: Insertar metadatos en VehicleImages (BlobName, BlobUrl, SizeBytes, ContentType, IsPrimary, SortOrder)
    alt Guardado en BD exitoso
        API-->>FE: 201 Created (VehicleImageDto)
        FE-->>Staff: Imagen visible en galería del vehículo
    else Error al guardar metadatos en SQL Server
        App->>Blob: Compensación: Eliminar blob recién subido
        API-->>FE: 500 Internal Server Error (ProblemDetails)
        FE-->>Staff: Notifica error sin dejar archivos huérfanos
    end
```
