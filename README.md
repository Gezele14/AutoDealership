# AutoDealership

Plataforma web empresarial para la gestión de concesionario de automóviles construida como **Monolito Modular** con **ASP.NET Core 10 Web API**, **Entity Framework Core**, **SQL Server**, **Azure Blob Storage (Azurite en local)** y **React + TypeScript + Vite + Tailwind CSS + shadcn/ui**.

## Documentación técnica

- [Análisis funcional y requisitos (incluye estado de Etapa 0)](docs/requirements.md)
- [Casos de uso y diagramas de interacción](docs/use-cases.md)
- [Reglas de negocio e invariantes](docs/business-rules.md)
- [Arquitectura técnica y diagramas](docs/architecture.md)
- [Módulos y límites del sistema](docs/modules.md)
- [Diseño inicial de API REST](docs/api-design.md)
- [Diseño de seguridad, autenticación y autorización](docs/security-design.md)
- [Diseño de estadísticas, dashboard y reportes](docs/analytics-design.md)
- [Matriz de trazabilidad](docs/traceability-matrix.md)
- [Decisiones de arquitectura (ADRs)](docs/technical-decisions.md)
- [Estructura del proyecto](docs/project-structure.md)

> **Estado actual del proyecto**: Etapa 0 (Fundación técnica, Docker Compose, pruebas unitarias/integración/frontend y smoke tests E2E) verificada; Etapa 1 (Análisis y Arquitectura) documentada en `/docs`. Aún no existen tablas comerciales ni endpoints de negocio.

---

## Requisitos previos

- [.NET 10 SDK](https://dotnet.microsoft.com/)
- [Node.js LTS](https://nodejs.org/) y `npm`
- [Git](https://git-scm.com/)
- [Docker Desktop](https://www.docker.com/products/docker-desktop/) (para ejecutar el entorno completo con SQL Server Developer y Azurite)

---

## Arranque con Docker Compose (recomendado)

1. Crea el archivo local `.env` a partir de la plantilla (nunca commitees `.env`):

   ```powershell
   Copy-Item .env.example .env
   ```

2. Edita `.env` y reemplaza **todos** los valores `CHANGE_ME_*` con valores reales locales:
   - `SQL_SA_PASSWORD`: contraseña fuerte de SQL Server (mínimo 8 caracteres, mayúsculas, minúsculas, dígito y símbolo).
   - `AZURITE_ACCOUNT_NAME` y `AZURITE_ACCOUNT_KEY`: cuenta/clave local de Azurite (por ejemplo la cuenta de emulador local de Azurite).
   - `JWT_SIGNING_KEY`: clave secreta local de al menos 32 caracteres.

3. Valida la configuración de Compose y levanta los servicios:

   ```powershell
   docker compose config
   docker compose up --build
   ```

4. Verifica los endpoints del entorno levantado:
   - **Frontend (React)**: `http://localhost:5173`
   - **Backend Liveness**: `http://localhost:5000/health/live`
   - **Backend Readiness (SQL Server + Azurite)**: `http://localhost:5000/health/ready`
   - **OpenAPI (Development)**: `http://localhost:5000/openapi/v1.json`

### Coherencia de orígenes y cookies locales
- El navegador siempre accede a **ambos** servicios mediante **`localhost`** (`http://localhost:5173` y `http://localhost:5000`).
- Distintos puertos en `localhost` son **distintos orígenes** (requieren CORS explícito con `AllowCredentials`, nunca `AllowAnyOrigin`), pero pertenecen al **mismo sitio (*same-site*)**, garantizando el funcionamiento coherente de cookies `HttpOnly` con `SameSite=Lax`.
- Entre contenedores de Docker la comunicación usa nombres internos de servicio (`sqlserver:1433` y `http://azurite:10000`).

### Azurite en desarrollo
- Los datos de Azurite persisten en el volumen Docker `azurite-data` montado en `/data`.
- El contenedor de blobs (`vehicle-images`) se crea automáticamente en modo `Development` (`BlobStorage:AutoCreateContainer=true`) al inicializar/usar `AzureBlobStorageService`.

---

## Ejecución local sin Docker (desarrollo y pruebas)

### Backend (.NET 10)
Configura secretos locales mediante `dotnet user-secrets` dentro de `backend/src/AutoDealership.Api`:

```powershell
cd backend/src/AutoDealership.Api
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Server=localhost,1433;Database=AutoDealershipDb;User Id=sa;Password=<TU_PASSWORD>;TrustServerCertificate=True;"
dotnet user-secrets set "BlobStorage:ConnectionString" "<TU_AZURITE_OR_AZURE_CONNECTION_STRING>"
```

Compilación y pruebas (las pruebas de Etapa 0 no requieren SQL Server externo):

```powershell
cd backend
dotnet build
dotnet test
```

> **Migraciones de EF Core**: La API **nunca** ejecuta migraciones automáticamente al iniciar. A partir de la Etapa 1 se aplicarán explícitamente mediante `dotnet ef database update`.

### Frontend (React + Vite + Vitest)

```powershell
cd frontend
Copy-Item .env.example .env.local
npm.cmd install
npm.cmd run lint
npm.cmd test
npm.cmd run build
npm.cmd run dev
```

*(Si PowerShell bloquea `npm`, puedes usar `npm.cmd` o ejecutar `Set-ExecutionPolicy -Scope CurrentUser RemoteSigned`).*

### Pruebas E2E (Playwright)

```powershell
cd e2e
npm.cmd install
npx.cmd playwright install chromium
npm.cmd test
```

> **Nota sobre pruebas de integración**: En Etapa 0 las pruebas de integración validan `/health/live`, `/health/ready`, CORS, CSRF y manejo global de errores mediante sustituciones controladas sin requerir SQL Server ni Azurite externos. A partir de las siguientes etapas se añadirán pruebas de integración reales contra SQL Server y Azurite.
