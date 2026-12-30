# Registro de Decisiones de Arquitectura (ADRs) — AutoDealership

Este documento registra las decisiones arquitectónicas clave de **AutoDealership**. Cada ADR incluye contexto, problema, opciones consideradas, decisión, justificación, consecuencias y estado (`Propuesto`, `Aprobado` o `Rechazado`). Ninguna decisión nueva se marca como `Aprobado` sin confirmación explícita del usuario.

---

## ADR-001: Monolito modular frente a microservicios

- **Estado**: Aprobado
- **Contexto**: AutoDealership agrupa dominios fuertemente relacionados (catálogo, inventario, cotizaciones, ventas, clientes, empleados, analítica y auditoría) con necesidad de transacciones ACID locales y entregas iterativas ordenadas.
- **Problema**: Elegir un estilo arquitectónico que mantenga fronteras claras por módulo sin introducir la complejidad operativa de sistemas distribuidos.
- **Opciones consideradas**:
  1. Monolito modular en un único proceso ASP.NET Core 10.
  2. Arquitectura de microservicios independientes con comunicación HTTP/mensajería y Sagas.
  3. Monolito plano sin separación modular.
- **Decisión**: Implementar un **Monolito Modular** con módulos cohesivos dentro de un único despliegue de backend.
- **Justificación**: Permite transacciones ACID nativas en SQL Server (críticas en ventas + inventario + cotizaciones), menor latencia, depuración simple y evolución futura a extracción de módulos si el negocio lo requiere.
- **Consecuencias**:
  - *Positivas*: Simplicidad operativa, alta consistencia transaccional y pruebas de integración directas.
  - *Negativas*: Exige disciplina de equipo para no crear dependencias cruzadas indebidas entre módulos.

---

## ADR-002: Arquitectura por capas (`Domain`, `Application`, `Infrastructure`, `Api`)

- **Estado**: Aprobado
- **Contexto**: El proyecto requiere mantenibilidad empresarial, principios SOLID, alta testabilidad con xUnit y desacoplamiento entre reglas de negocio e infraestructura.
- **Problema**: Evitar que controladores, EF Core, Identity y Azure SDK queden acoplados a las reglas del negocio.
- **Opciones consideradas**:
  1. Arquitectura por capas de 4 proyectos con dependencias hacia el centro (`Domain` ← `Application` ← `Infrastructure` / `Api`).
  2. Arquitectura de 2 capas (Controllers → DbContext).
  3. Arquitectura hexagonal con múltiples adaptadores por operación (sobreingeniería).
- **Decisión**: Mantener 4 capas estrictas (`AutoDealership.Domain`, `AutoDealership.Application`, `AutoDealership.Infrastructure`, `AutoDealership.Api`), combinando `Service Pattern` y `Repository Pattern` únicamente donde aporten abstracción real (y servicios de lectura proyectada para analítica).
- **Justificación**: Aísla `Domain` con cero dependencias externas, mantiene contratos explícitos vía DTOs y permite sustituir infraestructura en pruebas.
- **Consecuencias**:
  - *Positivas*: Reglas de negocio fácilmente probables y bajo acoplamiento.
  - *Negativas*: Mayor número de archivos de contrato y mapeo DTO ↔ Entidad.

---

## ADR-003: Uso de Entity Framework Core como ORM y motor de migraciones

- **Estado**: Aprobado
- **Contexto**: El backend en ASP.NET Core 10 interactúa con SQL Server y ASP.NET Core Identity, requiriendo modelo relacional normalizado, concurrencia optimista (`RowVersion`) y evolución controlada del esquema.
- **Problema**: Seleccionar el mecanismo de acceso a datos y versionado de esquema más seguro y productivo para el stack .NET 10.
- **Opciones consideradas**:
  1. Entity Framework Core 10 con configuraciones Fluent API y migraciones explícitas.
  2. Micro-ORM (Dapper) con scripts SQL manuales para todo el CRUD.
  3. ADO.NET puro.
- **Decisión**: Utilizar **Entity Framework Core 10** con configuraciones Fluent API, consultas parametrizadas, `AsNoTracking()` para lecturas/analítica y migraciones aplicadas **únicamente mediante comandos explícitos** (nunca al arranque de la API).
- **Justificación**: Integración nativa con ASP.NET Core Identity, soporte de primera clase para `RowVersion`, estrategias de reintento (`EnableRetryOnFailure`), migraciones versionadas en Git y prevención automática de SQL Injection.
- **Consecuencias**:
  - *Positivas*: Alta productividad, integridad tipada y control versionado de esquema.
  - *Negativas*: Requiere cuidar proyecciones en consultas de lectura para evitar sobrecarga de *tracking* o consultas N+1.

---

## ADR-004: Microsoft SQL Server (relacional 3FN) frente a NoSQL

- **Estado**: Aprobado
- **Contexto**: El negocio maneja relaciones estrictas (`Brand → VehicleModel → VehicleUnit → Quotations / Sales`), unicidad de `VIN`, restricción de una sola venta `Completed` por unidad y agregaciones financieras.
- **Problema**: Definir el motor de base de datos que garantice integridad referencial, consistencia transaccional y consultas analíticas precisas.
- **Opciones consideradas**:
  1. Microsoft SQL Server con modelo relacional normalizado hasta 3FN.
  2. Base de datos documental NoSQL (ej. MongoDB).
- **Decisión**: Utilizar **Microsoft SQL Server** (Developer en Docker Compose local) con normalización hasta 3FN, claves foráneas con `ON DELETE RESTRICT` en historiales e índices únicos filtrados.
- **Justificación**: Los requisitos de integridad financiera, prevención física de doble venta y reportes agregados son resueltos de forma nativa por un motor relacional ACID.
- **Consecuencias**:
  - *Positivas*: Integridad garantizada a nivel de motor, transacciones robustas y excelente rendimiento en agregaciones.
  - *Negativas*: Cambios de esquema requieren migraciones planificadas.

---

## ADR-005: Almacenamiento externo de imágenes en Azure Blob Storage (y Azurite local)

- **Estado**: Aprobado
- **Contexto**: Cada `VehicleUnit` admite al menos 3 fotografías (hasta un límite configurable, ej. 15).
- **Problema**: Almacenar archivos binarios en SQL Server inflaría respaldos, degradaría caché/memoria y encarecería la base de datos.
- **Opciones consideradas**:
  1. Azure Blob Storage para binarios + SQL Server únicamente para referencias y metadatos (`VehicleImages`), usando **Azurite** en desarrollo local.
  2. Almacenamiento `VARBINARY(MAX)` en SQL Server.
  3. Sistema de archivos local del servidor API.
- **Decisión**: Almacenar binarios exclusivamente en **Azure Blob Storage** detrás de `IBlobStorageService`, con **Azurite** (volumen persistente `azurite-data`) en Docker Compose local y compensación de borrado si falla SQL Server.
- **Justificación**: Mantiene SQL Server liviano, permite entrega directa de imágenes por URL pública (`BlobStorage:PublicBaseUrl`) y desacopla almacenamiento del host API.
- **Consecuencias**:
  - *Positivas*: Escalabilidad de medios, respaldos rápidos de BD y paridad local/nube.
  - *Negativas*: Escritura coordinada entre dos sistemas (mitigada con compensación de borrado para evitar huérfanos).

---

## ADR-006: Estrategia de autenticación, sesiones, bloqueo y protección CSRF

- **Estado**: Aprobado
- **Contexto**: La SPA React (`localhost:5173`) consume la Web API (`localhost:5000`) con tres roles (`Customer`, `Employee`, `Administrator`), 9 permisos granulares asignables a `Employee` y recuperación de contraseña por correo electrónico.
- **Problema**: Diseñar sesiones seguras frente a XSS, CSRF, fuerza bruta y robo de tokens, con revocación efectiva al desactivar usuarios y permisos aplicados en backend.
- **Opciones consideradas**:
  1. ASP.NET Core Identity + JWT Access Token de **15 minutos** en memoria + Refresh Token rotatorio de **7 días** en cookie `HttpOnly` (con detección de reutilización) + *lockout* de **5 intentos / 15 minutos** + CSRF Signed Double-Submit (`IDataProtectionProvider`) + recuperación por correo (Mailpit en local / SMTP seguro en producción) + autorización backend por políticas.
  2. JWT guardado en `localStorage`.
  3. Sesiones 100% por cookie sin JWT.
- **Decisión**: Adoptar la **Opción 1**, prohibiendo `localStorage` para tokens, exigiendo `Origin`/`Referer` + firma criptográfica + comparación `FixedTimeEquals` en CSRF, reservando anulación de ventas y administración de usuarios/empleados/roles/permisos exclusivamente a `Administrator`, e incluyendo recuperación de contraseña sin enumeración de correos ni registro de tokens en logs.
- **Justificación**: Minimiza el impacto de XSS, bloquea CSRF incluso ante *cookie tossing*, mitiga fuerza bruta con Identity *lockout* y permite revocación inmediata de sesiones.
- **Consecuencias**:
  - *Positivas*: Seguridad de nivel empresarial y control granular en backend.
  - *Negativas*: Requiere coherencia de orígenes `localhost` en desarrollo, CORS explícito con `AllowCredentials`, *silent refresh* al recargar la página y servicio SMTP (Mailpit) en el entorno local.

---

## ADR-007: Organización MVP idiomática en el frontend

- **Estado**: Aprobado
- **Contexto**: El frontend utiliza React + TypeScript + Vite + Tailwind CSS + shadcn/ui + Recharts y requiere separar claramente estado/lógica de presentación de los componentes visuales.
- **Problema**: Evitar componentes React monolíticos que mezclen llamadas HTTP, validaciones y renderizado, sin forzar un MVP imperativo incompatible con React.
- **Opciones consideradas**:
  1. Organización modular MVP idiomática `src/modules/<modulo>/{model,presenter,view}`.
  2. Lógica de negocio y llamadas `fetch` directamente dentro de componentes React.
  3. MVP clásico imperativo con interfaces de vista mutables.
- **Decisión**: Adoptar **MVP idiomático por módulo** (`model/` para DTOs y llamadas API, `presenter/` para hooks/estado y lógica de presentación testeable con Vitest, `view/` para componentes presentacionales puros).
- **Justificación**: Respeta el modelo declarativo de React mientras logra separación real de responsabilidades y pruebas rápidas sin acoplamiento al DOM o red.
- **Consecuencias**:
  - *Positivas*: Alta testabilidad con Vitest y vistas limpias/reutilizables.
  - *Negativas*: Requiere disciplina para no introducir llamadas a `httpClient` dentro de `view/`.

---

## ADR-008: Manejo de concurrencia optimista con `RowVersion`

- **Estado**: Aprobado
- **Contexto**: Múltiples empleados pueden editar inventario, tomar cotizaciones o intentar registrar la venta del mismo automóvil físico simultáneamente.
- **Problema**: Prevenir sobrescrituras silenciosas y doble venta de la misma `VehicleUnit` sin introducir bloqueos pesimistas prolongados que degraden la concurrencia.
- **Opciones consideradas**:
  1. Concurrencia optimista con columna `RowVersion` (`rowversion` en SQL Server) + índice único filtrado para ventas `Completed` + respuesta `409 Conflict`.
  2. Bloqueos pesimistas (`UPDLOCK`/`HOLDLOCK`) prolongados durante la edición en UI.
  3. Sin control de concurrencia (*last write wins*).
- **Decisión**: Implementar **concurrencia optimista con `RowVersion`** en `VehicleUnit`, `Quotation` y `Sale`, respaldada por restricciones únicas en SQL Server y traducción uniforme a `409 Conflict` (`ProblemDetails`).
- **Justificación**: Protege la integridad del inventario y ventas con excelente rendimiento y experiencia clara de resolución de conflictos.
- **Consecuencias**:
  - *Positivas*: Cero sobrescrituras silenciosas y protección absoluta contra doble venta.
  - *Negativas*: Los contratos de edición/venta deben transportar `rowVersion` y el frontend debe manejar `409 Conflict` recargando la entidad.

---

## ADR-009: Manejo de transacciones con `EnableRetryOnFailure` y estrategia de ejecución

- **Estado**: Aprobado
- **Contexto**: `AppDbContext` habilita `EnableRetryOnFailure()` para resiliencia ante fallos transitorios de SQL Server, mientras operaciones como `CreateSale` y `CancelSale` requieren transacciones explícitas multi-entidad.
- **Problema**: En EF Core, abrir `BeginTransactionAsync()` directamente con `EnableRetryOnFailure()` activo lanza una excepción de estrategia de ejecución si no se envuelve correctamente.
- **Opciones consideradas**:
  1. Mantener `EnableRetryOnFailure()` y encapsular toda transacción explícita mediante `IUnitOfWork.ExecuteInTransactionAsync(...)` usando `dbContext.Database.CreateExecutionStrategy().ExecuteAsync(...)`.
  2. Desactivar `EnableRetryOnFailure()`.
- **Decisión**: Adoptar la **Opción 1** centralizando la ejecución transaccional en `UnitOfWork`.
- **Justificación**: Combina resiliencia frente a errores transitorios de SQL Server con atomicidad estricta en ventas, anulaciones y operaciones compuestas.
- **Consecuencias**:
  - *Positivas*: Código transaccional limpio, reutilizable y compatible con reintentos de EF Core.
  - *Negativas*: Todas las operaciones dentro del bloque transaccional deben diseñarse de manera idempotente ante reintentos.

---

## ADR-010: Estrategia de auditoría e historial de operaciones (`AuditLogs`)

- **Estado**: **Aprobado**
- **Contexto**: El sistema requiere trazabilidad formal de operaciones críticas: registro y anulación de ventas (con motivo obligatorio y administrador responsable), cambios de estado de inventario (incluida reserva manual), asignación/revocación de permisos y gestión de empleados/administradores.
- **Problema**: Definir cómo persistir el historial de auditoría de modo que sea confiable, consultable desde el panel administrativo e imposible de perder si falla la transacción o de quedar huérfano ante un rollback.
- **Opciones consideradas**:
  1. Tabla `AuditLogs` en SQL Server escrita **dentro de la misma transacción** de la operación auditable mediante `IAuditService` (registrando actor, acción, entidad afectada, fecha UTC y contexto necesario, sin contraseñas, tokens, secretos ni datos sensibles innecesarios).
  2. Registro únicamente en archivos de log de texto (difícil de consultar y filtrar desde la UI de administración).
  3. *Change Data Capture (CDC)* o triggers SQL (desacoplados del contexto de usuario/motivo de negocio y más difíciles de probar con EF Core).
- **Decisión**: Adoptar la **Opción 1** (tabla `AuditLogs` transaccional de solo inserción, inmutable desde la aplicación, con permisos de base de datos que restrinjan `UPDATE` y `DELETE` para la cuenta de la aplicación, y consulta exclusiva para `Administrator`).
- **Justificación**: Garantiza atomicidad (sin auditoría fantasma ante rollbacks), captura el motivo de negocio y el usuario real autenticado, y permite consultas paginadas rápidas en el panel administrativo.
- **Consecuencias y limitación técnica**:
  - *Positivas*: Trazabilidad íntegra, auditable y fácil de probar en `IntegrationTests`.
  - *Negativas*: Crecimiento progresivo de la tabla `AuditLogs` (requerirá política de retención/archivado en producción).
  - *Limitación técnica de inmutabilidad*: La inmutabilidad está garantizada a nivel de código de aplicación (sin endpoints ni métodos de modificación/borrado) y mediante permisos de BD restringidos para la cuenta de aplicación; sin embargo, **no es absoluta** frente a un administrador de infraestructura o DBA con privilegios superiores (`sysadmin` o acceso directo al motor SQL Server). Si en el futuro se requiriera inmutabilidad criptográfica ante administradores de infraestructura, debería evaluarse SQL Server Ledger o replicación a almacenamiento WORM externo.
