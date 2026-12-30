# Arquitectura Técnica del Sistema — AutoDealership

## 1. Estilo arquitectónico y stack tecnológico

**AutoDealership** adopta una arquitectura de **Monolito Modular por Capas** en el backend y una **SPA modular con patrón MVP idiomático** en el frontend. No se utilizan microservicios.

| Dimensión | Tecnología aprobada |
|---|---|
| **Frontend** | React, TypeScript, Vite, Tailwind CSS, shadcn/ui, Recharts |
| **Backend** | C#, ASP.NET Core 10 Web API, Entity Framework Core, ASP.NET Core Identity, FluentValidation |
| **Persistencia** | Microsoft SQL Server (modelo relacional 3FN, fechas almacenadas en UTC) |
| **Almacenamiento de imágenes** | Azure Blob Storage (Azurite en desarrollo local) |
| **Pruebas** | xUnit (Backend), Vitest (Frontend), Playwright (E2E) |
| **Entorno local** | Docker Compose (`sqlserver`, `azurite`, `backend`, `frontend`) |

---

## 2. Diagrama 1 — Arquitectura general

```mermaid
flowchart TB
    subgraph Browser["Navegador Web (localhost:5173)"]
        subgraph SPA["Frontend SPA (React + TypeScript + Vite)"]
            PubUI["Portal Público y Cliente (Views)"]
            AdmUI["Panel Administrativo (Views + Recharts)"]
            Pres["Presenters (Estado UI, validación y coordinación)"]
            Mod["Models / API Clients (httpClient sin localStorage)"]
            PubUI <--> Pres
            AdmUI <--> Pres
            Pres <--> Mod
        end
    end

    subgraph Backend["Backend — Monolito Modular (ASP.NET Core 10 — localhost:5000)"]
        API["Capa API (Controllers, Middlewares, CORS, CSRF, Auth Policies, Health)"]
        App["Capa Application (Servicios por módulo, DTOs, FluentValidation, Contratos)"]
        Dom["Capa Domain (Entidades, Enums, Invariantes, Excepciones de dominio)"]
        Infra["Capa Infrastructure (EF Core AppDbContext, Identity, Repositories, Blob Storage, Audit)"]

        API --> App
        App --> Dom
        Infra --> App
        Infra --> Dom
        API -.->|"Composición DI"| Infra
    end

    subgraph Data["Servicios de Persistencia y Objetos"]
        SQL["Microsoft SQL Server (Datos relacionales 3FN + Metadatos de imágenes + AuditLogs)"]
        Blob["Azure Blob Storage / Azurite (Binarios de fotografías)"]
    end

    Mod <-->|"HTTPS/HTTP REST JSON (DTOs + JWT memoria + Cookies HttpOnly/CSRF)"| API
    Infra <-->|"EF Core + EnableRetryOnFailure + Transacciones"| SQL
    Infra <-->|"Azure.Storage.Blobs SDK"| Blob
    PubUI -.->|"Lectura directa de fotografías por URL pública"| Blob
    AdmUI -.->|"Previsualización de fotografías por URL pública"| Blob
```

---

## 3. Arquitectura del Backend (Monolito Modular por Capas)

### 3.1 Diagrama 2 — Componentes del backend

```mermaid
flowchart TB
    subgraph ApiLayer["AutoDealership.Api"]
        MW1["GlobalExceptionMiddleware (RFC 7807)"]
        MW2["CORS explícito (AllowCredentials)"]
        MW3["CsrfProtectionMiddleware (Signed Double-Submit)"]
        MW4["Authentication & Policy Authorization"]
        CTRL["Controllers finos por módulo + /health/live + /health/ready"]
        MW1 --> MW2 --> MW3 --> MW4 --> CTRL
    end

    subgraph AppLayer["AutoDealership.Application"]
        VAL["FluentValidation Validators"]
        SRV["Application Services por módulo"]
        DTO["Request / Response DTOs"]
        IFACE["Contratos: IUnitOfWork, IBlobStorageService, IAuditService, IDateTimeProvider, Repositories"]
        VAL --> SRV
        SRV --> DTO
        SRV --> IFACE
    end

    subgraph DomainLayer["AutoDealership.Domain"]
        ENT["Entidades de negocio y reglas invariantes"]
        ENUM["Enums de estado (VehicleUnitStatus, QuotationStatus, SaleStatus)"]
        DEX["DomainException / Concurrency / BaseEntity"]
    end

    subgraph InfraLayer["AutoDealership.Infrastructure"]
        DB["AppDbContext (EF Core + Identity + Fluent API)"]
        UOW["UnitOfWork + ExecutionStrategy"]
        REPO["Repositories concretos"]
        ID["Identity + JwtTokenService + RefreshTokenStore"]
        BLOB["AzureBlobStorageService + BlobStorageHealthCheck"]
        AUD["AuditService (escritura en misma transacción)"]
    end

    CTRL --> VAL
    CTRL --> SRV
    SRV --> ENT
    SRV --> ENUM
    DB --> ENT
    REPO --> DB
    UOW --> DB
    ID --> DB
    AUD --> DB
    IFACE -.->|"Implementado por"| InfraLayer
```

### 3.2 Responsabilidades y límites por capa

| Capa | Dependencias permitidas | Responsabilidades | Prohibiciones |
|---|---|---|---|
| **Domain** | Ninguna (solo BCL .NET) | Entidades conceptuales, enumeraciones, métodos de transición de estado, invariantes de negocio y `DomainException`. | Prohibido referenciar EF Core, Identity, ASP.NET Core, Azure SDK o DTOs HTTP. |
| **Application** | `Domain` (+ `FluentValidation`) | Casos de uso por módulo (`Services`), DTOs de entrada/salida, validadores FluentValidation, contratos de infraestructura (`IUnitOfWork`, `IBlobStorageService`, `IAuditService`, repositorios específicos). | Prohibido depender de `Infrastructure` o `Api`, construir respuestas HTTP o usar `DbContext` directamente. |
| **Infrastructure** | `Application`, `Domain` | `AppDbContext`, configuraciones Fluent API, migraciones EF Core, ASP.NET Core Identity, emisión/verificación JWT y almacén de Refresh Tokens, `AzureBlobStorageService`, `AuditService`, `SystemDateTimeProvider`, Health Checks. | Prohibido contener reglas de negocio comerciales que correspondan a `Domain` o `Application`. |
| **Api** | `Application`, `Infrastructure` (solo DI) | Controladores REST finos, middlewares (`GlobalExceptionMiddleware`, `CsrfProtectionMiddleware`), CORS, políticas de autorización, OpenAPI y endpoints `/health/live`, `/health/ready`. | Prohibido ejecutar lógica de negocio, abrir transacciones o exponer entidades de `Domain` directamente. |

### 3.3 Patrones pragmáticos (evitando sobreingeniería)
- **Entidades**: encapsulan transiciones de estado y reglas locales (p. ej., `VehicleUnit.MarkAsSold()`, `Quotation.ConvertToSale()`).
- **Servicios de aplicación (`Service Pattern`)**: orquestan casos de uso, validaciones transversales, coordinación entre módulos y transacciones.
- **Repositorios (`Repository Pattern`)**: se implementan por agregado donde aporten encapsulación real de acceso a datos; las consultas complejas de lectura/analítica (`Analytics`, reportes, catálogo filtrado) utilizan servicios de consulta de solo lectura (`AsNoTracking`) proyectados directamente a DTOs en `Infrastructure` detrás de una interfaz en `Application`, evitando repositorios genéricos vacíos.
- **Validaciones**: validación estructural de contratos con **FluentValidation** antes de ejecutar lógica; invariantes de negocio en `Domain`/`Application`; integridad física en SQL Server.
- **Manejo de errores**: centralizado en `GlobalExceptionMiddleware` devolviendo siempre RFC 7807 (`application/problem+json`): `DomainException` → `400`/`409`, `DbUpdateConcurrencyException` → `409 Conflict`, `UnauthorizedAccessException` → `401`, no autorizado → `403`, recurso inexistente → `404`, error no controlado → `500` (sin *stack trace* en producción).
- **Transacciones**: `AppDbContext` usa `EnableRetryOnFailure()`. Toda transacción explícita debe ejecutarse mediante `IUnitOfWork.ExecuteInTransactionAsync(...)`, que internamente invoca `dbContext.Database.CreateExecutionStrategy().ExecuteAsync(...)`.
- **Logging y auditoría**: logging estructurado con `ILogger<T>` (nunca registrar contraseñas, tokens ni secretos); auditoría de negocio persistida en `AuditLogs` dentro de la misma transacción de la operación auditable.

---

## 4. Arquitectura del Frontend (MVP idiomático en React)

> **Aclaración arquitectónica**: React es una librería declarativa basada en componentes y **no implementa el patrón MVP de forma nativa**. En AutoDealership se adopta una **organización MVP idiomática** por módulo (`src/modules/<modulo>/{model,presenter,view}`) para mantener la lógica de presentación y estado desacoplada de los componentes visuales y facilitar pruebas unitarias rápidas con Vitest.

### 4.1 Diagrama 3 — Organización del frontend

```mermaid
flowchart TB
    subgraph AppShell["src/app/"]
        Router["React Router (Rutas Públicas vs. Panel Admin)"]
        AuthCtx["AuthContext (Estado de sesión en memoria + Silent Refresh)"]
        Guards["Route Guards (RequireAuth, RequireRole, RequirePermission)"]
        Layouts["PublicLayout / CustomerLayout / AdminLayout"]
        Router --> Guards --> Layouts
        AuthCtx --> Guards
    end

    subgraph Modules["src/modules/<modulo>/ (MVP idiomático)"]
        View["view/ (Componentes React puros + Tailwind + shadcn/ui + Recharts)"]
        Presenter["presenter/ (Custom hooks / lógica de presentación, estado UI y validaciones)"]
        Model["model/ (DTOs TypeScript + llamadas al API Client del módulo)"]
        View <-->|"Props + callbacks"| Presenter
        Presenter <-->|"Casos de uso HTTP"| Model
    end

    subgraph Shared["src/shared/"]
        Http["api/httpClient.ts (JWT en memoria, credentials:include, X-XSRF-TOKEN)"]
        UI["components/ui/ (shadcn/ui)"]
        Utils["utils/ (dateFormat America/Costa_Rica, cn, currency)"]
        Types["types/ (PagedResult, ProblemDetails, Permissions)"]
    end

    Layouts --> View
    Model --> Http
    View --> UI
    Presenter --> Utils
    Model --> Types
```

### 4.2 Responsabilidades y convenciones del frontend
- **Model (`model/`)**: define interfaces DTO equivalentes a los contratos REST y encapsula las llamadas usando `shared/api/httpClient.ts`. No contiene lógica de React.
- **Presenter (`presenter/`)**: gestiona estado local de pantalla (`loading`, `error`, `items`, `filters`, formularios), formatea datos para presentación y coordina llamadas a `model/`. Es testeable con Vitest sin depender de la API real.
- **View (`view/`)**: componentes React declarativos con Tailwind CSS, shadcn/ui y Recharts (solo en `analytics`). No llaman a `fetch`/`httpClient` ni contienen reglas de negocio.
- **Gestión de estado**: estado global mínimo en `app/` únicamente para sesión (`AuthContext` con usuario, rol y permisos en memoria); estado de dominio/pantalla contenido en cada `presenter/`.
- **Comunicación con la API y manejo de errores**: `httpClient.ts` adjunta `Authorization: Bearer <token>` desde memoria, envía `credentials: 'include'`, adjunta `X-XSRF-TOKEN` en mutaciones, soporta *silent refresh* ante `401` y parsea `ProblemDetails` RFC 7807 en mensajes comprensibles en español.
- **Rutas y separación Pública vs. Administrativa**:
  - **Públicas (`/`, `/catalogo`, `/vehiculos/:id`, `/login`, `/registro`)**: bajo `PublicLayout`.
  - **Cliente autenticado (`/mi-perfil`, `/mis-cotizaciones`)**: protegidas por `RequireAuth` + rol `Customer`.
  - **Panel Administrativo (`/admin/*`)**: bajo `AdminLayout`, protegidas por `RequireAuth` + `RequireRole(['Employee', 'Administrator'])` y `RequirePermission(...)` como mejora de UX (la autorización real siempre reside en backend).

---

## 5. Seguridad, autenticación y almacenamiento de imágenes

> El detalle normativo de seguridad se encuentra en [security-design.md](./security-design.md). En Etapa 0 solo existe la infraestructura preliminar (`AuthCookieOptions`, `CsrfTokenService` Signed Double-Submit, `CsrfProtectionMiddleware`, `CorsOptions` y `httpClient.ts`); los endpoints comerciales de autenticación y políticas de permisos se implementarán en etapas posteriores.

### Estrategia de almacenamiento de imágenes (Azure Blob Storage / Azurite)
- **Flujo de carga**: validación previa (extensión, MIME, *magic bytes*, tamaño máximo y cupo por vehículo) → subida a Blob Storage con `BlobName` único (GUID) → inserción de metadatos en SQL Server (`VehicleImages`).
- **Prevención de archivos huérfanos**: si falla la escritura en SQL Server después de subir el binario, el servicio ejecuta compensación inmediata (`DeleteAsync(blobName)`). Si falla el borrado en Blob Storage al eliminar una imagen, se registra el `BlobName` en log estructurado para limpieza diferida sin dejar enlaces rotos en SQL Server.
- **Separación de URLs en local**: el backend escribe usando `http://azurite:10000/...` (red interna Docker) y construye URLs de lectura para el navegador usando `BlobStorage:PublicBaseUrl` (`http://localhost:10000/...`).

---

## 6. Diagramas de flujos críticos y despliegue

### 6.1 Diagrama 4 — Flujo de autenticación y renovación

```mermaid
sequenceDiagram
    actor User as Usuario
    participant SPA as Frontend SPA (AuthContext / httpClient)
    participant API as ASP.NET Core API (Auth + CSRF Middleware)
    participant Id as ASP.NET Core Identity + SQL Server

    User->>SPA: Ingresa correo y contraseña
    SPA->>API: POST /api/auth/login (credentials: include)
    API->>Id: Verifica usuario, IsActive, lockout y password hash
    alt Credenciales válidas
        API->>Id: Lee roles/permisos y guarda hash de RefreshToken (FamilyId)
        API-->>SPA: 200 OK (JWT AccessToken en JSON + RefreshToken en Cookie HttpOnly + XSRF-TOKEN firmada)
        SPA-->>User: Guarda JWT solo en memoria y redirige según rol
    else Inválidas o cuenta bloqueada/inactiva
        API-->>SPA: 401 / 403 / 423 (ProblemDetails)
        SPA-->>User: Muestra error en español
    end

    Note over SPA,API: Recarga de página (silent refresh) o AccessToken expirado
    SPA->>API: POST /api/auth/refresh (Cookie HttpOnly + Header X-XSRF-TOKEN + Origin)
    API->>API: Valida Origin + Double-Submit firmado (FixedTimeEquals)
    API->>Id: Valida hash de RefreshToken
    alt Token válido y activo
        API->>Id: Marca token previo como reemplazado y emite nuevo (rotación)
        API-->>SPA: 200 OK (Nuevo JWT en memoria + nueva Cookie HttpOnly)
    else Token ya usado (reutilización detectada)
        API->>Id: Revoca toda la FamilyId de sesiones
        API-->>SPA: 401 Unauthorized (ProblemDetails)
    end
```

### 6.2 Diagrama 5 — Flujo de cotización

```mermaid
sequenceDiagram
    actor C as Customer
    actor E as Employee (Quotations.Manage)
    participant SPA as Frontend SPA
    participant API as QuotationsController / QuotationService
    participant DB as SQL Server

    C->>SPA: Solicita cotización en ficha de vehículo Available
    SPA->>API: POST /api/quotations (Bearer JWT + CreateQuotationDto)
    API->>DB: Verifica VehicleUnit = Available y sin cotización activa duplicada
    alt Válido
        API->>DB: Inserta Quotation (Pending, ListPriceSnapshot, CreatedAtUtc)
        API-->>SPA: 201 Created (QuotationDto)
    else Unidad Reserved/Sold/Inactive o duplicada
        API-->>SPA: 409 Conflict (ProblemDetails)
    end

    Note over E,DB: Atención comercial
    E->>SPA: Asigna y responde cotización (precio, descuento, vigencia, RowVersion)
    SPA->>API: PUT /api/quotations/{id}/respond (Bearer JWT)
    API->>DB: Valida permiso, estado válido y RowVersion
    API->>DB: Actualiza Quotation (Quoted, QuotedPrice, ValidUntilUtc) + AuditLog
    API-->>SPA: 200 OK (QuotationDto)
```

### 6.3 Diagrama 6 — Flujo de venta transaccional

```mermaid
sequenceDiagram
    actor E as Employee (Sales.Create)
    participant SPA as Frontend SPA
    participant API as SalesController / SaleService
    participant DB as SQL Server

    E->>SPA: Registra venta (cliente, VehicleUnitId, RowVersion, cotización opcional, pago)
    SPA->>API: POST /api/sales (Bearer JWT + CreateSaleDto)
    API->>DB: CreateExecutionStrategy().ExecuteAsync -> BEGIN TRANSACTION
    API->>DB: Lee VehicleUnit y valida Status (Available/Reserved) y RowVersion
    alt Disponible y sin conflicto de concurrencia
        API->>DB: Inserta Sale (Completed, folio único, FinalPrice, SoldAtUtc)
        API->>DB: Actualiza VehicleUnit (Status = Sold)
        opt Cotización origen válida
            API->>DB: Actualiza Quotation origen (ConvertedToSale)
        end
        API->>DB: Cancela otras cotizaciones abiertas de la misma VehicleUnit
        API->>DB: Inserta AuditLog (SaleCreated)
        API->>DB: COMMIT TRANSACTION
        API-->>SPA: 201 Created (SaleDto)
    else Unidad ya vendida o DbUpdateConcurrencyException
        API->>DB: ROLLBACK TRANSACTION
        API-->>SPA: 409 Conflict (ProblemDetails: CONCURRENCY_CONFLICT)
    end
```

### 6.4 Diagrama 7 — Flujo de carga de fotografías

```mermaid
sequenceDiagram
    actor S as Employee (VehicleImages.Manage) / Admin
    participant SPA as Frontend SPA
    participant API as VehicleImagesController / VehicleImageService
    participant Blob as Azure Blob Storage / Azurite
    participant DB as SQL Server

    S->>SPA: Selecciona fotografía(s) del vehículo
    SPA->>API: POST /api/vehicles/{vehicleUnitId}/images (multipart/form-data)
    API->>DB: Verifica VehicleUnit existente y cupo máximo
    API->>API: Valida extensión, MIME, magic bytes y tamaño máximo
    API->>Blob: Sube binario con BlobName único (GUID)
    Blob-->>API: Confirmación de escritura
    API->>DB: Inserta metadatos en VehicleImages (BlobName, BlobUrl, SizeBytes, IsPrimary, SortOrder)
    alt Persistencia exitosa en SQL Server
        API-->>SPA: 201 Created (VehicleImageDto)
    else Error al guardar metadatos en SQL Server
        API->>Blob: Compensación: DeleteIfExistsAsync(BlobName)
        API-->>SPA: 500 Internal Server Error (ProblemDetails)
    end
```

### 6.5 Diagrama 8 — Despliegue local mediante Docker Compose

```mermaid
flowchart LR
    Browser["Navegador del desarrollador (Windows Host)"]

    subgraph DockerHost["Docker Compose — Red autodealership-net (bridge)"]
        FE["frontend (React + Vite) :5173"]
        BE["backend (ASP.NET Core 10) :8080"]
        SQL["sqlserver (SQL Server 2022 Developer) :1433"]
        AZ["azurite (Azure Blob Emulator) :10000"]

        VolSQL[("Volumen sqlserver-data (/var/opt/mssql)")]
        VolAZ[("Volumen azurite-data (/data)")]

        BE -->|"Server=sqlserver,1433"| SQL
        BE -->|"http://azurite:10000/devstoreaccount1"| AZ
        SQL --- VolSQL
        AZ --- VolAZ
    end

    Browser -->|"http://localhost:5173"| FE
    Browser -->|"http://localhost:5000 (VITE_API_BASE_URL)"| BE
    Browser -.->|"http://localhost:10000 (BlobStorage:PublicBaseUrl)"| AZ
```
