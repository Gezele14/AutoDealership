# Registro de Decisiones Arquitectónicas (ADRs) — AutoDealership

Este documento registra las decisiones arquitectónicas clave de **AutoDealership**, su contexto, alternativas evaluadas y consecuencias. Todas las decisiones listadas han sido revisadas y aprobadas como línea base de arquitectura.

---

## ADR-001: Monolito modular frente a microservicios

- **Estado**: Aceptado (Directriz base del proyecto)
- **Contexto**: AutoDealership abarca múltiples dominios comerciales estrechamente relacionados (catálogo, inventario, cotizaciones, ventas, clientes, empleados y analítica) que requieren fuerte consistencia transaccional (ej. registrar una venta, marcar vehículo como `Sold` y cerrar cotizaciones abiertas de forma atómica) y un desarrollo ágil y mantenible.
- **Decisión**: Implementar el backend como un **Monolito Modular** en ASP.NET Core 10, organizando el código internamente en módulos cohesivos con fronteras claras y comunicación en proceso mediante contratos de la capa `Application`.
- **Alternativas consideradas**:
  - *Microservicios*: Exige mensajería distribuida, transacciones distribuidas (patrón Saga), mayor complejidad operativa, latencia de red entre servicios y sobrecosto de despliegue innecesario para el alcance actual.
  - *Monolito tradicional sin modularización*: Tiende a acoplar controladores y consultas en una estructura difícil de mantener y probar a medida que crece.
- **Consecuencias**:
  - **Positivas**: Transacciones ACID locales simples en SQL Server, despliegue unificado, menor latencia, depuración directa y posibilidad real de extraer un módulo en el futuro si el crecimiento lo justifica.
  - **Negativas / Riesgos**: Requiere disciplina arquitectónica estricta para evitar dependencias cruzadas indebidas entre módulos (se mitigará con estructura por módulos y revisiones en cada etapa).

---

## ADR-002: Microsoft SQL Server (relacional 3FN) frente a NoSQL

- **Estado**: Aceptado (Directriz base del proyecto)
- **Contexto**: El dominio del concesionario es altamente relacional (Marcas → Modelos → Unidades físicas con VIN único → Cotizaciones → Ventas → Clientes/Empleados) y exige integridad referencial estricta, transacciones atómicas y consultas agregadas complejas para dashboards y reportes.
- **Decisión**: Utilizar **Microsoft SQL Server** con un modelo relacional normalizado hasta **3FN**, administrado mediante **Entity Framework Core** y migraciones versionadas.
- **Alternativas consideradas**:
  - *Base de datos documental NoSQL (ej. MongoDB)*: Facilita esquemas flexibles, pero dificulta la integridad referencial fuerte, requiere duplicación de datos para consultas cruzadas y complica reportes agregados y transacciones multi-entidad.
- **Consecuencias**:
  - **Positivas**: Integridad referencial garantizada por el motor (`FOREIGN KEY`, índices únicos filtrados, `RowVersion`), transacciones ACID nativas, soporte excelente en EF Core y consultas agregadas eficientes para el módulo de `Analytics`.
  - **Negativas / Riesgos**: Los cambios de esquema requieren migraciones planificadas y disciplina para evitar desnormalización accidental.

---

## ADR-003: Almacenamiento externo de imágenes en Azure Blob Storage

- **Estado**: Aceptado (incluyendo Azurite para desarrollo local)
- **Contexto**: Cada vehículo contará con una galería de múltiples fotografías de alta resolución. Guardar archivos binarios (`VARBINARY(MAX)`) en SQL Server incrementa el tamaño de respaldos, degrada el rendimiento de memoria/caché de la base de datos y encarece el almacenamiento.
- **Decisión**: Almacenar todos los archivos binarios de imágenes en **Azure Blob Storage** y guardar únicamente sus referencias y metadatos (`BlobName`, `BlobUrl`, `ContentType`, `SizeBytes`, `IsPrimary`, `SortOrder`) en la tabla `VehicleImages` de SQL Server. En entornos de desarrollo local se propone utilizar **Azurite** (emulador oficial de Azure Storage) detrás de la interfaz `IBlobStorageService`.
- **Alternativas consideradas**:
  - *Almacenamiento en SQL Server*: Descartado explícitamente por reglas de arquitectura y rendimiento.
  - *Almacenamiento en sistema de archivos local del servidor API*: Acopla la API al disco del host, dificulta escalado horizontal y complica respaldos.
- **Consecuencias**:
  - **Positivas**: Base de datos liviana y rápida, entrega directa y eficiente de imágenes, escalabilidad de almacenamiento y fácil integración con CDN si se requiere en el futuro.
  - **Negativas / Riesgos**: La escritura involucra dos sistemas (Blob Storage + SQL Server); se mitiga implementando lógica de compensación (eliminar el blob si falla la inserción de metadatos en SQL Server).

---

## ADR-004: Patrón MVP (Model-View-Presenter) en el frontend con React

- **Estado**: Aceptado (implementación idiomática de MVP en React)
- **Contexto**: El frontend utiliza React + TypeScript + Vite + Tailwind CSS + shadcn/ui + Recharts. Se requiere mantener las entidades/modelos completamente independientes de los componentes visuales y garantizar alta facilidad de pruebas con Vitest.
- **Decisión**: Aplicar el patrón **MVP** por cada módulo funcional (`model/`, `presenter/`, `view/`) de forma idiomática para React:
  - **Model**: DTOs y clientes HTTP del módulo.
  - **Presenter**: Lógica de presentación, estado, validaciones y coordinación de casos de uso encapsulada en módulos/hooks testeables independientemente del DOM.
  - **View**: Componentes React presentacionales puros que solo renderizan datos recibidos y delegan eventos al Presenter.
- **Alternativas consideradas**:
  - *Lógica directa dentro de componentes React*: Genera componentes monolíticos difíciles de probar y viola la separación de responsabilidades.
  - *MVP clásico con interfaces mutables y clases imperativas*: Lucha contra el modelo declarativo de React y añade código repetitivo innecesario.
- **Consecuencias**:
  - **Positivas**: Vistas limpias y reutilizables, Presenters probables con Vitest de manera rápida y determinista, y bajo acoplamiento con la librería de UI.
  - **Negativas / Riesgos**: Requiere respetar estrictamente la convención de carpetas y no mezclar llamadas HTTP en componentes `view/`.

---

## ADR-005: Separación por capas (`Domain`, `Application`, `Infrastructure`, `Api`) y patrones Repository / Service

- **Estado**: Aceptado (Directriz base del proyecto)
- **Contexto**: Se requiere una arquitectura empresarial mantenible, alineada con SOLID, donde la lógica de negocio no se duplique ni dependa de detalles de infraestructura (EF Core, Identity, Azure SDK, HTTP).
- **Decisión**: Estructurar el backend en cuatro proyectos con dependencias estrictamente unidireccionales hacia el centro:
  - `Domain` (sin dependencias)
  - `Application` (depende solo de `Domain`)
  - `Infrastructure` (depende de `Application` y `Domain`)
  - `Api` (depende de `Application` y registra DI de `Infrastructure`)
  - Aplicar **Repository Pattern** únicamente donde aporte abstracción real de persistencia y **Service Pattern** en `Application` para orquestar casos de uso, evitando repositorios genéricos vacíos que oculten capacidades de consulta proyectada o compliquen reportes de `Analytics`.
- **Alternativas consideradas**:
  - *Arquitectura de 2 capas (Controllers → DbContext)*: Rápida al inicio pero mezcla lógica de negocio, persistencia y transporte; dificulta pruebas unitarias.
  - *Repositorio genérico estricto sobre cada tabla*: Suele derivar en abstracciones con fugas (`IQueryable` expuesto) o consultas ineficientes en dashboards/reportes.
- **Consecuencias**:
  - **Positivas**: Reglas de negocio aisladas y fáciles de probar con xUnit, intercambio sencillo de infraestructura (ej. mock de `IBlobStorageService`), y contratos explícitos mediante DTOs.
  - **Negativas / Riesgos**: Mayor cantidad inicial de archivos y mapeos DTO ↔ Entidad, compensado ampliamente por la claridad y mantenibilidad a mediano plazo.

---

## ADR-006: Estrategia de autenticación y autorización (Identity + JWT + Refresh Cookie + Permisos granulares)

- **Estado**: Aceptado
- **Contexto**: El frontend es una SPA en React/Vite que consume una ASP.NET Core 10 Web API. Además de los tres roles base (`Customer`, `Employee`, `Administrator`), el rol `Employee` requiere permisos granulares configurables por el administrador.
- **Decisión propuesta**:
  1. Usar **ASP.NET Core Identity** para gestión segura de usuarios, hashing de contraseñas, roles, *claims* y bloqueo de cuenta (*lockout*).
  2. Emitir un **JWT Access Token** de corta duración (ej. 15 minutos) mantenido únicamente en memoria en el frontend (nunca en `localStorage`, reduciendo riesgo de robo vía XSS). Al recargar la página, la SPA realiza un *silent refresh* contra `/api/auth/refresh` para restaurar el token en memoria.
  3. Emitir un **Refresh Token** de mayor duración (ej. 7 días) persistido en SQL Server en formato hasheado (`FamilyId` + `ReplacedByTokenHash`) y enviado **exclusivamente** mediante cookie `HttpOnly` (`Secure` y `SameSite` configurados por entorno; en desarrollo ambos servicios usan `localhost` para coherencia *same-site*), con **rotación en cada uso**, detección de reutilización (revocando toda la familia de sesión) y revocación inmediata en logout o desactivación de usuario.
  4. Implementar protección **CSRF** mediante *Double-Submit Cookie* (`XSRF-TOKEN` + encabezado `X-XSRF-TOKEN` comparados en tiempo constante) junto con validación de `Origin` contra la lista explícita de orígenes permitidos en CORS (`AllowCredentials`, nunca `AllowAnyOrigin`).
  5. Implementar autorización granular para `Employee` mediante **Policy-based Authorization** sobre *claims* de permisos (`Customers.View`, `Customers.Manage`, `Inventory.View`, `Inventory.Manage`, `VehicleImages.Manage`, `Quotations.View`, `Quotations.Manage`, `Sales.View`, `Sales.Create`).
  6. Mantener como capacidades **estrictamente exclusivas de `Administrator`** (no asignables a `Employee`): anulación de ventas, gestión de empleados, gestión de administradores, gestión de usuarios/roles/permisos, dashboard administrativo y reportes comerciales.
- **Alternativas consideradas**:
  - *JWT almacenado en `localStorage` sin Refresh Token*: Vulnerable a extracción por XSS y difícil de revocar ante desactivación de empleados.
  - *Autenticación 100% por Cookies de ASP.NET Core Identity*: Válida para SPA en el mismo dominio, pero requiere gestión explícita de tokens antiforgery (CSRF) en cada mutación y ofrece menor flexibilidad si se incorporan clientes móviles o integraciones API futuras.
- **Consecuencias**:
  - **Positivas**: Alta seguridad contra XSS y sesiones comprometidas, revocación efectiva de empleados desactivados, compatibilidad nativa con OpenAPI/Swagger y autorización fina por permiso.
  - **Negativas / Riesgos**: Requiere configurar correctamente CORS con credenciales (`AllowCredentials`) y política de cookies entre orígenes en desarrollo y producción.
