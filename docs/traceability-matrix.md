# Matriz de Trazabilidad — AutoDealership

Esta matriz vincula cada requerimiento funcional y no funcional con sus casos de uso, módulos, reglas de negocio, componentes arquitectónicos y estrategia de pruebas futuras.

---

## 1. Trazabilidad de requerimientos funcionales

| Requerimiento | Casos de uso | Módulo | Reglas de negocio | Componentes arquitectónicos | Pruebas futuras |
|---|---|---|---|---|---|
| `RF-AUT-01` Registro `Customer` | `UC-CUS-03` | Authentication & Profile | `RN-SEG-01`, `RN-SEG-02`, `RN-SEG-03` | `AuthController`, `AuthService`, `Identity`, `Customer`, `modules/auth` | UnitTests (validator), IntegrationTests (SQL real), Vitest (presenter), Playwright |
| `RF-AUT-02` Login + JWT/Cookie | `UC-CUS-03` | Authentication & Profile | `RN-SEG-01`, `RN-SEG-04`, `RN-SEG-05` | `AuthController`, `JwtTokenService`, `AuthCookieOptions`, `CsrfTokenService`, `httpClient.ts` | UnitTests, IntegrationTests (lockout, cookie `HttpOnly`), Vitest, Playwright |
| `RF-AUT-03` Silent Refresh + rotación + reuse | `UC-CUS-03` | Authentication & Profile | `RN-SEG-05`, `RN-SEG-06` | `AuthController`, `RefreshTokenStore`, `CsrfProtectionMiddleware`, `AuthContext` | IntegrationTests (rotación, detección de reutilización, CSRF), Playwright |
| `RF-AUT-04` Logout y revocación | `UC-CUS-03` | Authentication & Profile | `RN-SEG-05`, `RN-SEG-06` | `AuthController`, `RefreshTokenStore`, `CsrfProtectionMiddleware` | IntegrationTests (refresh tras logout falla `401`), Playwright |
| `RF-AUT-05` Perfil propio y contraseña | `UC-CUS-04` | Authentication & Profile | `RN-SEG-01`, `RN-SEG-03` | `ProfileController`, `ProfileService`, `modules/profile` | UnitTests, IntegrationTests (aislamiento de usuario), Vitest |
| `RF-AUT-06` Recuperación de contraseña | `UC-CUS-07` | Authentication & Profile | `RN-SEG-01`, `RN-SEG-05`, `RN-SEG-09` | `AuthController`, `AuthService`, `IEmailService` (Mailpit/SMTP), Rate Limiting | IntegrationTests (sin enumeración de correo, expiración/uso único de token, revocación de sesiones, `429`), Playwright |
| `RF-CLI-01..03` Gestión de clientes | `UC-EMP-01` | Customers | `RN-CLI-01`, `RN-SEG-04`, `RN-SEG-07` | `CustomersController`, `CustomerService`, `Customer`, `modules/customers` | UnitTests, IntegrationTests (permiso `Customers.*`, baja lógica), Vitest |
| `RF-EMP-01..03` Gestión de empleados | `UC-ADM-01` | Employees | `RN-EMP-01`, `RN-SEG-04`, `RN-SEG-07`, `RN-AUD-01` | `EmployeesController`, `EmployeeService`, `Employee`, `AuditService`, `modules/administration` | IntegrationTests (`AdminOnly`, revocación al desactivar), Vitest |
| `RF-ROL-01..03` Roles, permisos y admins | `UC-ADM-02`, `UC-ADM-03` | Roles & Permissions | `RN-SEG-07`, `RN-SEG-08`, `RN-AUD-01` | `PermissionsController`, `AdministratorsController`, `Identity Claims`, `AuthorizationPolicies` | IntegrationTests (catálogo 9 permisos, rechazo último admin y auto-desactivación) |
| `RF-CAT-01..03` Catálogo público y visitas | `UC-CUS-01`, `UC-CUS-02` | Public Catalog & Visits | `RN-INV-02`, `RN-INV-03`, `RN-IMG-01`, `RN-ANA-01` | `CatalogController`, `CatalogQueryService`, `VehicleVisit`, `modules/catalog` | IntegrationTests (oculta `Sold`/`Inactive`, etiqueta `Reserved`, deduplicación visitas), Vitest, Playwright |
| `RF-MAR-01..02` Marcas y modelos | `UC-EMP-02` | Brands & Models | `RN-INV-01` | `BrandsController`, `ModelsController`, `Brand`, `VehicleModel`, `modules/inventory` | UnitTests, IntegrationTests (unicidad, integridad referencial) |
| `RF-INV-01..03` Inventario físico y reserva manual | `UC-EMP-03` | Vehicle Inventory | `RN-INV-01..06`, `RN-IMG-02`, `RN-CON-01`, `RN-MON-01`, `RN-AUD-01` | `InventoryController`, `InventoryService`, `VehicleUnit` (`VIN`, `RowVersion`, `CRC`), `AuditService` | UnitTests (transiciones estado), IntegrationTests (`VIN` único, exige ≥ 3 fotos confirmadas para `Available`, reserva manual + auditoría, `RowVersion` 409, bloquea `Sold` manual), Vitest |
| `RF-IMG-01..03` Fotografías de vehículos | `UC-EMP-04` | Vehicle Images | `RN-IMG-01..04` | `VehicleImagesController`, `VehicleImageService`, `AzureBlobStorageService`, `VehicleImage` | UnitTests (validación archivo/compensación), IntegrationTests (Azurite real, ≥3 fotos, `IsPrimary` único) |
| `RF-COT-01..04` Cotizaciones (`CRC`, 15 días) | `UC-CUS-05`, `UC-CUS-06`, `UC-EMP-05` | Quotations | `RN-COT-01..05`, `RN-INV-02`, `RN-INV-06`, `RN-CON-01`, `RN-MON-01` | `QuotationsController`, `QuotationService`, `Quotation` (`ValidUntilUtc`, `RowVersion`), `modules/quotations` | UnitTests (máquina de estados, vigencia 15 días), IntegrationTests (rechaza `Reserved`, expiración dinámica `ValidUntilUtc < UtcNow`, aprobar no reserva auto, aislamiento entre clientes), Playwright |
| `RF-VEN-01..02` Registro y consulta de ventas | `UC-EMP-06` | Sales | `RN-VEN-01..03`, `RN-CON-01`, `RN-CON-02`, `RN-AUD-01` | `SalesController`, `SaleService`, `IUnitOfWork` (`CreateExecutionStrategy`), `Sale`, `modules/sales` | UnitTests, IntegrationTests (venta concurrente → solo 1 gana y otra recibe `409`, cancela cotizaciones abiertas), Playwright |
| `RF-VEN-03` Anulación de venta | `UC-ADM-04` | Sales | `RN-VEN-04`, `RN-VEN-05`, `RN-SEG-08`, `RN-AUD-01` | `SalesController`, `SaleService`, `AuditService` | IntegrationTests (`Employee` recibe `403`, motivo obligatorio, no duplicable, verifica compatibilidad al restaurar) |
| `RF-DSH-01..02` Dashboard administrativo | `UC-ADM-05` | Analytics & Reports | `RN-ANA-01`, `RN-ANA-02`, `RN-SEG-08` | `AnalyticsController`, `AnalyticsQueryService` (`AsNoTracking`), `modules/analytics` (Recharts) | IntegrationTests (`AdminOnly`, excluye ventas `Cancelled`, agrupa UTC→`America/Costa_Rica`), Vitest |
| `RF-REP-01..02` Reportes y CSV | `UC-ADM-06` | Analytics & Reports | `RN-ANA-02`, `RN-ANA-03`, `RN-SEG-08` | `ReportsController`, `ReportService`, `CsvExportService` | UnitTests (sanitización fórmula CSV), IntegrationTests (`AdminOnly`, consistencia con dashboard) |
| `RF-AUD-01..02` Auditoría (`ADR-010`) | `UC-ADM-07` | Audit Trail | `RN-AUD-01`, `RN-AUD-02`, `RN-SEG-08` | `AuditLogsController`, `AuditService`, `AuditLog` (sin `UPDATE`/`DELETE`, permisos BD restringidos) | IntegrationTests (rollback no deja auditoría, `AdminOnly`, sin secretos en metadatos, inmutabilidad desde app) |

---

## 2. Trazabilidad de requerimientos no funcionales

| RNF | Mecanismo arquitectónico | Verificación prevista |
|---|---|---|
| `RNF-01` Seguridad | Identity (*lockout* 5/15m), JWT 15m memoria, Refresh 7d `HttpOnly`, CSRF Signed Double-Submit, Recuperación Mailpit/SMTP + *rate limiting*, CORS explícito, Policies | IntegrationTests (Etapa 0 + Etapa 3) y E2E Playwright |
| `RNF-02` Rendimiento | `PagedResult<T>`, `AsNoTracking()`, agregaciones en SQL Server, Azure Blob Storage | Pruebas de integración + inspección de queries EF Core |
| `RNF-03` Escalabilidad | Monolito modular stateless en capa API, almacenamiento externo de blobs | Revisión arquitectónica por etapa |
| `RNF-04` Disponibilidad | `/health/live`, `/health/ready`, `EnableRetryOnFailure` | IntegrationTests + validación Docker Compose |
| `RNF-05` Mantenibilidad | 4 capas estrictas, MVP idiomático, 0 warnings/errors | `dotnet build`, `eslint`, `tsc -b`, revisión de referencias |
| `RNF-06` Usabilidad | Español, Tailwind + shadcn/ui, `formatCostaRicaDateTime` | Vitest + Playwright |
| `RNF-07` Auditoría | `AuditLogs` transaccional sin `UPDATE`/`DELETE` desde app y permisos BD restringidos (`ADR-010`) | IntegrationTests sobre ventas, anulaciones, reservas y permisos |
| `RNF-08` Integridad de datos | 3FN, `VIN` único, índices filtrados (`IsPrimary`, venta `Completed`), `RowVersion`, `RESTRICT` | IntegrationTests contra SQL Server real (Etapa 2+) |
| `RNF-09` Manejo de errores | `GlobalExceptionMiddleware` → RFC 7807 `application/problem+json` | IntegrationTests (400/401/403/404/409/500) |
| `RNF-10` Protección PII | DTOs estrictos, aislamiento por `CustomerId`, logs sin secretos | Auditoría de código + IntegrationTests |
| `RNF-11` Respaldos/recuperación | Volúmenes persistentes Docker + migraciones manuales explícitas | Validación de persistencia Docker + documentación operativa |
| `RNF-12` Pruebas y calidad | xUnit (Unit + Integration), Vitest, Playwright, datos sintéticos | Ejecución de las 4 suites en cada etapa |
