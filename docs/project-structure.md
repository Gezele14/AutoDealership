# Estructura del Proyecto y Organización del Repositorio — AutoDealership

## 1. Estrategia de repositorio

Se adopta un **Monorepo** bajo `d:\Projects\SportCarStore` gestionado con **Git y GitHub**, agrupando backend, frontend, pruebas E2E y documentación técnica para mantener sincronizados los contratos de API, migraciones y entregables de cada etapa.

---

## 2. Árbol de carpetas propuesto

```text
SportCarStore/
├── docs/                                # Documentación técnica viva del proyecto
│   ├── requirements.md                  # Análisis funcional y requisitos no funcionales
│   ├── use-cases.md                     # Casos de uso detallados y diagrama Mermaid
│   ├── architecture.md                  # Arquitectura técnica y diagramas de secuencia
│   ├── technical-decisions.md           # Registros de Decisiones Arquitectónicas (ADRs)
│   └── project-structure.md             # Organización del repositorio y convenciones
│
├── backend/                             # Solución .NET 10 (Monolito Modular por Capas)
│   ├── AutoDealership.slnx              # Archivo de solución .NET
│   ├── Directory.Build.props            # Propiedades compartidas (TargetFramework, Nullable, Analyzers)
│   ├── src/
│   │   ├── AutoDealership.Domain/
│   │   │   ├── Common/                  # BaseEntity, IAuditableEntity, DomainException
│   │   │   ├── Customers/               # Customer
│   │   │   ├── Employees/               # Employee
│   │   │   ├── Vehicles/                # Brand, VehicleModel, VehicleCategory, VehicleUnit, VehicleImage, VehicleVisit, Enums
│   │   │   ├── Quotations/              # Quotation, QuotationStatus
│   │   │   └── Sales/                   # Sale, SaleStatus, PaymentMethod
│   │   │
│   │   ├── AutoDealership.Application/
│   │   │   ├── Common/                  # Interfaces (IUnitOfWork, IBlobStorageService, ICurrentUserService, PagedResult, Result)
│   │   │   ├── Modules/
│   │   │   │   ├── Authentication/      # DTOs, Validators, Interfaces, AuthService
│   │   │   │   ├── UsersAndRoles/       # Permissions catalog, Roles & Claims services
│   │   │   │   ├── Customers/           # DTOs, Validators, CustomerService
│   │   │   │   ├── Employees/           # DTOs, Validators, EmployeeService
│   │   │   │   ├── VehicleCatalog/      # Queries de catálogo público, filtros, DTOs
│   │   │   │   ├── VehicleInventory/    # Gestión de marcas, modelos y unidades físicas
│   │   │   │   ├── VehicleImages/       # Carga, ordenamiento, imagen principal y borrado
│   │   │   │   ├── VehicleVisits/       # Registro deduplicado de visitas
│   │   │   │   ├── Quotations/          # Solicitud, bandeja, respuesta y cancelación
│   │   │   │   ├── Sales/               # Registro transaccional de ventas y anulación
│   │   │   │   ├── Analytics/           # KPIs de dashboard y reportes comerciales + CSV
│   │   │   │   └── Administration/      # Gestión de administradores y auditoría
│   │   │   └── DependencyInjection.cs
│   │   │
│   │   ├── AutoDealership.Infrastructure/
│   │   │   ├── Persistence/
│   │   │   │   ├── AppDbContext.cs
│   │   │   │   ├── UnitOfWork.cs
│   │   │   │   ├── Configurations/      # Fluent API por entidad (3FN, índices, RowVersion)
│   │   │   │   ├── Migrations/          # Migraciones EF Core
│   │   │   │   └── Seed/                # Seeder controlado por configuración (sin secretos)
│   │   │   ├── Identity/                # ApplicationUser, ApplicationRole, RefreshToken, TokenService
│   │   │   ├── Repositories/            # Implementaciones específicas de repositorios
│   │   │   ├── Storage/                 # AzureBlobStorageService (Azure / Azurite)
│   │   │   └── DependencyInjection.cs
│   │   │
│   │   └── AutoDealership.Api/
│   │       ├── Controllers/             # Controladores REST agrupados por módulo
│   │       ├── Authorization/           # Políticas basadas en roles y permisos (claims)
│   │       ├── Middleware/              # Manejo global de excepciones (ProblemDetails)
│   │       ├── Program.cs               # Composición de DI, OpenAPI, CORS, HealthChecks
│   │       ├── appsettings.json         # Configuración sin credenciales ni secretos
│   │       └── appsettings.Development.json
│   │
│   └── tests/
│       ├── AutoDealership.UnitTests/        # xUnit: reglas de Domain, Validators y Services
│       └── AutoDealership.IntegrationTests/ # xUnit: WebApplicationFactory + EF Core / SQL Server
│
├── frontend/                            # SPA React + TypeScript + Vite
│   ├── index.html
│   ├── package.json
│   ├── tsconfig.json
│   ├── vite.config.ts
│   ├── vitest.config.ts
│   ├── tailwind.config.ts               # (o configuración CSS v4 según versión instalada)
│   ├── src/
│   │   ├── main.tsx
│   │   ├── app/                         # App.tsx, router, layouts (Public, Customer, Staff), AuthProvider, Guards
│   │   ├── shared/
│   │   │   ├── api/                     # Cliente HTTP central + interceptor de refresh token
│   │   │   ├── components/
│   │   │   │   └── ui/                  # Componentes generados de shadcn/ui
│   │   │   ├── types/                   # Tipos compartidos (PagedResult, ApiError, Permissions)
│   │   │   └── utils/                   # Formateadores de moneda/fecha, utilidades CSS
│   │   └── modules/                     # Módulos funcionales bajo patrón MVP
│   │       ├── auth/                    #   ├── model/  ├── presenter/  └── view/
│   │       ├── profile/                 #   ├── model/  ├── presenter/  └── view/
│   │       ├── catalog/                 #   ├── model/  ├── presenter/  └── view/
│   │       ├── quotations/              #   ├── model/  ├── presenter/  └── view/
│   │       ├── customers/               #   ├── model/  ├── presenter/  └── view/
│   │       ├── inventory/               #   ├── model/  ├── presenter/  └── view/
│   │       ├── sales/                   #   ├── model/  ├── presenter/  └── view/
│   │       ├── analytics/               #   ├── model/  ├── presenter/  └── view/ (Recharts)
│   │       └── administration/          #   ├── model/  ├── presenter/  └── view/
│   └── tests/                           # Pruebas Vitest de presenters, servicios y vistas
│
├── e2e/                                 # Pruebas End-to-End con Playwright
│   ├── package.json
│   ├── playwright.config.ts
│   └── specs/                           # Flujos críticos (registro, catálogo, cotización, venta, dashboard)
│
├── .gitignore                           # Exclusión de bin/, obj/, node_modules/, .env, secretos locales
└── README.md                            # Guía de inicio rápido y enlace a /docs
```

---

## 3. Convenciones clave de organización

### 3.1 Backend (C# / ASP.NET Core 10)
- **Separación estricta**: `Domain` no referencia paquetes de EF Core, Identity ni Azure. `Application` no referencia `Infrastructure` ni `Api`.
- **DTOs obligatorios**: Ningún controlador devuelve o recibe entidades de `Domain` directamente.
- **Validación centralizada**: Todo DTO de comando/creación/edición cuenta con su `AbstractValidator<T>` en FluentValidation.
- **Secretos y configuración**: Cadenas de conexión de SQL Server, clave de firma JWT y cadena de Azure Blob Storage se gestionan exclusivamente vía `dotnet user-secrets` en desarrollo y variables de entorno en despliegue.

### 3.2 Frontend (React / TypeScript — MVP)
- Cada carpeta bajo `frontend/src/modules/<modulo>/` contiene exactamente tres subcapas:
  - `model/`: interfaces DTO y llamadas al cliente HTTP compartido.
  - `presenter/`: estado de pantalla, lógica de presentación, validaciones de UI y coordinación con `model/`.
  - `view/`: componentes React puros con Tailwind CSS y shadcn/ui que consumen el Presenter sin acceder a la API directamente.
- Variables de entorno del cliente (`VITE_API_BASE_URL`) se definen mediante `.env.example` (sin valores sensibles) y `.env.local` ignorado por Git.

### 3.3 Pruebas y calidad
- **xUnit (Backend)**:
  - `UnitTests`: pruebas rápidas y aisladas de entidades de dominio, validadores y servicios de aplicación.
  - `IntegrationTests`: en Etapa 0 validan infraestructura (`/health/live`, `/health/ready`, CORS, CSRF, `ProblemDetails`) con sustituciones controladas sin SQL Server externo; a partir de Etapa 1+ se añadirán pruebas de integración reales contra SQL Server y Azurite (Docker/Testcontainers) para validar migraciones, transacciones, concurrencia `RowVersion` y almacenamiento real de blobs.
- **Vitest (Frontend)**: pruebas unitarias sobre `presenter/` y pruebas de renderizado/interacción sobre `view/`.
- **Playwright (E2E)**: pruebas de flujos completos de negocio sobre frontend + backend integrados utilizando únicamente datos sintéticos.

### 3.4 Control de versiones (Git / GitHub)
- Rama principal protegida: `main`.
- Ramas por etapa o funcionalidad: `feat/stage-0-setup`, `feat/stage-1-domain-db`, etc.
- Mensajes de commit claros bajo convención *Conventional Commits* (`docs:`, `feat:`, `fix:`, `test:`, `refactor:`).
