# Diseño Inicial de API REST y Contratos de Integración — AutoDealership

Este documento define la propuesta inicial de endpoints REST, autorización, contratos conceptuales (DTOs) y códigos de respuesta HTTP para **AutoDealership**.

> **Alcance**: En la Etapa 1 no se implementan controladores, DTOs ni esquema SQL. Todos los errores devuelven formato RFC 7807 (`application/problem+json`). Todas las fechas en contratos JSON se transmiten en **ISO-8601 UTC** (`Z`) y el frontend las presenta en `America/Costa_Rica`.

---

## 1. Convenciones generales de la API

- **Prefijo base**: `/api/...` (excepto endpoints de infraestructura `/health/live` y `/health/ready`).
- **Moneda oficial**: todos los importes monetarios en DTOs se expresan exclusivamente en **`CRC` (Colón costarricense)** con precisión decimal exacta (nunca punto flotante).
- **Paginación estándar**: query params `?page=1&pageSize=20` devolviendo `PagedResult<T>` (`items`, `page`, `pageSize`, `totalCount`, `totalPages`).
- **Concurrencia optimista**: las operaciones `PUT`/`PATCH`/`POST` sobre entidades críticas reciben `rowVersion` (Base64) y devuelven `409 Conflict` ante desfase.
- **Protección CSRF**: obligatoria en mutaciones autenticadas por cookie (`/api/auth/refresh`, `/api/auth/logout`).

---

## 2. Infraestructura y Seguridad (Existentes en Etapa 0)

| Método | Ruta | Propósito | Actor / Permiso | Entrada / Salida conceptual | Códigos HTTP |
|---|---|---|---|---|---|
| `GET` | `/health/live` | Liveness de la API | Público | Salida: `{ status, checks }` | `200` |
| `GET` | `/health/ready` | Readiness (SQL Server + Blob Storage) | Público | Salida: `{ status, checks[] }` | `200`, `503` |
| `GET` | `/api/security/csrf` | Emitir/renovar cookie CSRF firmada | Público | Salida: `{ token }` + cookie `XSRF-TOKEN` | `200` |

---

## 3. Autenticación y Perfil (`/api/auth`, `/api/profile`)

| Método | Ruta | Propósito | Actor / Permiso | DTO Entrada / Salida conceptual | Códigos HTTP |
|---|---|---|---|---|---|
| `POST` | `/api/auth/register` | Registrar nuevo `Customer` | Público | In: `RegisterCustomerDto` / Out: `AuthSessionDto` | `201`, `400`, `409` |
| `POST` | `/api/auth/login` | Iniciar sesión | Público | In: `LoginDto` / Out: `AuthSessionDto` + Cookie `HttpOnly` Refresh | `200`, `400`, `401`, `403`, `423` |
| `POST` | `/api/auth/refresh` | Renovar Access Token con rotación | Cookie Refresh + CSRF | In: Cookie `HttpOnly` + `X-XSRF-TOKEN` / Out: `AuthSessionDto` | `200`, `401`, `403` |
| `POST` | `/api/auth/logout` | Revocar sesión y limpiar cookies | Cookie Refresh + CSRF | In: Cookie `HttpOnly` + `X-XSRF-TOKEN` / Out: vacío | `204`, `403` |
| `POST` | `/api/auth/forgot-password` | Solicitar recuperación de contraseña por correo (sin enumeración, con *rate limiting*) | Público | In: `ForgotPasswordDto` (`email`) / Out: mensaje genérico | `200`, `400`, `429` |
| `POST` | `/api/auth/reset-password` | Restablecer contraseña con token temporal y revocar sesiones | Público | In: `ResetPasswordDto` (`email`, `token`, `newPassword`) / Out: vacío | `204`, `400`, `429` |
| `GET` | `/api/profile` | Consultar perfil propio | Autenticado | Out: `MyProfileDto` | `200`, `401` |
| `PUT` | `/api/profile` | Actualizar datos personales propios | Autenticado | In: `UpdateMyProfileDto` / Out: `MyProfileDto` | `200`, `400`, `401` |
| `POST` | `/api/profile/change-password` | Cambiar contraseña propia | Autenticado | In: `ChangePasswordDto` / Out: vacío | `204`, `400`, `401` |

---

## 4. Catálogo Público y Visitas (`/api/catalog`)

| Método | Ruta | Propósito | Actor / Permiso | DTO Entrada / Salida conceptual | Códigos HTTP |
|---|---|---|---|---|---|
| `GET` | `/api/catalog/vehicles` | Buscar y filtrar vehículos (`Available`, `Reserved`) | Público | Query: filtros + paginación / Out: `PagedResult<CatalogVehicleItemDto>` | `200`, `400` |
| `GET` | `/api/catalog/vehicles/{id}` | Consultar ficha técnica y galería | Público | Out: `CatalogVehicleDetailDto` | `200`, `404` |
| `POST` | `/api/catalog/vehicles/{id}/visits` | Registrar visita deduplicada | Público | In: opcional `sessionKey` / Out: vacío | `204`, `404` |
| `GET` | `/api/catalog/filters` | Obtener marcas, modelos y categorías activas para filtros | Público | Out: `CatalogFiltersDto` | `200` |

---

## 5. Marcas, Modelos, Inventario e Imágenes (`/api/brands`, `/api/models`, `/api/inventory`)

| Método | Ruta | Propósito | Actor / Permiso | DTO Entrada / Salida conceptual | Códigos HTTP |
|---|---|---|---|---|---|
| `GET` | `/api/brands` | Listar marcas | `Inventory.View` / Admin | Out: `BrandDto[]` | `200`, `403` |
| `POST` | `/api/brands` | Crear marca | `Inventory.Manage` / Admin | In: `CreateBrandDto` / Out: `BrandDto` | `201`, `400`, `403`, `409` |
| `PUT` | `/api/brands/{id}` | Editar marca | `Inventory.Manage` / Admin | In: `UpdateBrandDto` / Out: `BrandDto` | `200`, `400`, `403`, `404`, `409` |
| `GET` | `/api/models` | Listar modelos (filtrable por `brandId`) | `Inventory.View` / Admin | Out: `VehicleModelDto[]` | `200`, `403` |
| `POST` | `/api/models` | Crear modelo | `Inventory.Manage` / Admin | In: `CreateVehicleModelDto` / Out: `VehicleModelDto` | `201`, `400`, `403`, `404`, `409` |
| `PUT` | `/api/models/{id}` | Editar modelo | `Inventory.Manage` / Admin | In: `UpdateVehicleModelDto` / Out: `VehicleModelDto` | `200`, `400`, `403`, `404`, `409` |
| `GET` | `/api/inventory/vehicles` | Listar todas las unidades físicas (todos los estados) | `Inventory.View` / Admin | Query: filtros + paginación / Out: `PagedResult<InventoryVehicleDto>` | `200`, `403` |
| `GET` | `/api/inventory/vehicles/{id}` | Consultar detalle administrativo + `rowVersion` | `Inventory.View` / Admin | Out: `InventoryVehicleDetailDto` | `200`, `403`, `404` |
| `POST` | `/api/inventory/vehicles` | Registrar nueva unidad física (`VIN` único) | `Inventory.Manage` / Admin | In: `CreateVehicleUnitDto` / Out: `InventoryVehicleDetailDto` | `201`, `400`, `403`, `409` |
| `PUT` | `/api/inventory/vehicles/{id}` | Editar unidad no vendida (con `rowVersion`) | `Inventory.Manage` / Admin | In: `UpdateVehicleUnitDto` / Out: `InventoryVehicleDetailDto` | `200`, `400`, `403`, `404`, `409` |
| `PATCH` | `/api/inventory/vehicles/{id}/status` | Cambiar estado manualmente (`Available`, `Reserved`, `Inactive`); exige ≥ 3 fotografías confirmadas en BD para `Available` y reserva manual para `Reserved` | `Inventory.Manage` / Admin | In: `ChangeVehicleStatusDto` (`status`, `rowVersion`) / Out: `InventoryVehicleDetailDto` | `200`, `400`, `403`, `404`, `409` |
| `GET` | `/api/inventory/vehicles/{id}/images` | Listar metadatos de imágenes de la unidad | `Inventory.View` / Admin | Out: `VehicleImageDto[]` | `200`, `403`, `404` |
| `POST` | `/api/inventory/vehicles/{id}/images` | Cargar fotografía(s) a Blob Storage | `VehicleImages.Manage` / Admin | In: `multipart/form-data` / Out: `VehicleImageDto[]` | `201`, `400`, `403`, `404`, `409` |
| `PATCH` | `/api/inventory/vehicles/{id}/images/{imageId}/primary` | Definir imagen principal única | `VehicleImages.Manage` / Admin | Out: `VehicleImageDto` | `200`, `403`, `404` |
| `PATCH` | `/api/inventory/vehicles/{id}/images/reorder` | Reordenar galería | `VehicleImages.Manage` / Admin | In: `ReorderVehicleImagesDto` / Out: `VehicleImageDto[]` | `200`, `400`, `403`, `404` |
| `DELETE` | `/api/inventory/vehicles/{id}/images/{imageId}` | Eliminar fotografía (BD + Blob Storage) | `VehicleImages.Manage` / Admin | Out: vacío | `204`, `403`, `404` |

---

## 6. Clientes (`/api/customers`)

| Método | Ruta | Propósito | Actor / Permiso | DTO Entrada / Salida conceptual | Códigos HTTP |
|---|---|---|---|---|---|
| `GET` | `/api/customers` | Listar/buscar clientes paginados | `Customers.View` / Admin | Out: `PagedResult<CustomerListItemDto>` | `200`, `403` |
| `GET` | `/api/customers/{id}` | Ficha integral (datos, cotizaciones, compras) | `Customers.View` / Admin | Out: `CustomerDetailDto` | `200`, `403`, `404` |
| `POST` | `/api/customers` | Alta asistida de cliente | `Customers.Manage` / Admin | In: `CreateCustomerDto` / Out: `CustomerDetailDto` | `201`, `400`, `403`, `409` |
| `PUT` | `/api/customers/{id}` | Editar datos del cliente | `Customers.Manage` / Admin | In: `UpdateCustomerDto` / Out: `CustomerDetailDto` | `200`, `400`, `403`, `404`, `409` |
| `PATCH` | `/api/customers/{id}/status` | Activar o desactivar lógicamente | `Customers.Manage` / Admin | In: `SetActiveStatusDto` / Out: `CustomerDetailDto` | `200`, `403`, `404` |

---

## 7. Cotizaciones (`/api/quotations`)

| Método | Ruta | Propósito | Actor / Permiso | DTO Entrada / Salida conceptual | Códigos HTTP |
|---|---|---|---|---|---|
| `POST` | `/api/quotations` | Solicitar cotización en `CRC` sobre unidad `Available` (vigencia 15 días: `ValidUntilUtc`) | `Customer` | In: `CreateQuotationDto` / Out: `QuotationDetailDto` | `201`, `400`, `401`, `409` |
| `GET` | `/api/quotations/my` | Listar cotizaciones propias del cliente | `Customer` | Out: `PagedResult<QuotationListItemDto>` | `200`, `401` |
| `GET` | `/api/quotations/my/{id}` | Ver detalle de cotización propia | `Customer` | Out: `QuotationDetailDto` | `200`, `403`, `404` |
| `POST` | `/api/quotations/my/{id}/cancel` | Cancelar cotización propia abierta | `Customer` | In: `rowVersion` / Out: `QuotationDetailDto` | `200`, `403`, `404`, `409` |
| `GET` | `/api/quotations` | Bandeja operativa de cotizaciones | `Quotations.View` / Admin | Query: filtros + paginación / Out: `PagedResult<QuotationListItemDto>` | `200`, `403` |
| `GET` | `/api/quotations/{id}` | Detalle administrativo de cotización | `Quotations.View` / Admin | Out: `QuotationDetailDto` | `200`, `403`, `404` |
| `PATCH` | `/api/quotations/{id}/assign` | Asignar empleado responsable (`InReview`) | `Quotations.Manage` / Admin | In: `AssignQuotationDto` (`employeeId`, `rowVersion`) / Out: `QuotationDetailDto` | `200`, `403`, `404`, `409` |
| `PUT` | `/api/quotations/{id}/respond` | Emitir oferta comercial (`Quoted`) | `Quotations.Manage` / Admin | In: `RespondQuotationDto` (`quotedPrice`, `discount`, `validUntilUtc`, `notes`, `rowVersion`) / Out: `QuotationDetailDto` | `200`, `400`, `403`, `404`, `409` |
| `PATCH` | `/api/quotations/{id}/status` | Aprobar o rechazar cotización vigente (`Approved`/`Rejected`; aprobar **no** reserva automáticamente el vehículo) | `Quotations.Manage` / Admin | In: `UpdateQuotationStatusDto` / Out: `QuotationDetailDto` | `200`, `400`, `403`, `404`, `409` |

---

## 8. Ventas (`/api/sales`)

| Método | Ruta | Propósito | Actor / Permiso | DTO Entrada / Salida conceptual | Códigos HTTP |
|---|---|---|---|---|---|
| `POST` | `/api/sales` | Registrar venta atómica transaccional | `Sales.Create` / Admin | In: `CreateSaleDto` (`customerId`, `vehicleUnitId`, `vehicleRowVersion`, `quotationId?`, `finalPrice`, `discount`, `paymentMethod`) / Out: `SaleDetailDto` | `201`, `400`, `403`, `404`, `409` |
| `GET` | `/api/sales` | Listar historial de ventas | `Sales.View` / Admin | Query: rango fechas, vendedor, estado / Out: `PagedResult<SaleListItemDto>` | `200`, `403` |
| `GET` | `/api/sales/{id}` | Detalle/comprobante de venta | `Sales.View` / Admin | Out: `SaleDetailDto` | `200`, `403`, `404` |
| `POST` | `/api/sales/{id}/cancel` | Anular venta registrada con motivo obligatorio | **Exclusivo `Administrator`** | In: `CancelSaleDto` (`reason`, `targetVehicleStatus`, `saleRowVersion`) / Out: `SaleDetailDto` | `200`, `400`, `403`, `404`, `409` |

---

## 9. Administración: Empleados, Permisos, Administradores y Auditoría

| Método | Ruta | Propósito | Actor / Permiso | DTO Entrada / Salida conceptual | Códigos HTTP |
|---|---|---|---|---|---|
| `GET` | `/api/admin/employees` | Listar empleados | **Exclusivo `Administrator`** | Out: `PagedResult<EmployeeListItemDto>` | `200`, `403` |
| `POST` | `/api/admin/employees` | Crear empleado + permisos iniciales | **Exclusivo `Administrator`** | In: `CreateEmployeeDto` / Out: `EmployeeDetailDto` | `201`, `400`, `403`, `409` |
| `PUT` | `/api/admin/employees/{id}` | Editar datos laborales | **Exclusivo `Administrator`** | In: `UpdateEmployeeDto` / Out: `EmployeeDetailDto` | `200`, `400`, `403`, `404`, `409` |
| `PATCH` | `/api/admin/employees/{id}/status` | Activar/desactivar empleado (revoca sesiones) | **Exclusivo `Administrator`** | In: `SetActiveStatusDto` / Out: `EmployeeDetailDto` | `200`, `403`, `404` |
| `GET` | `/api/admin/permissions` | Catálogo oficial de 9 permisos asignables | **Exclusivo `Administrator`** | Out: `PermissionDefinitionDto[]` | `200`, `403` |
| `PUT` | `/api/admin/employees/{id}/permissions` | Reemplazar permisos granulares de un empleado | **Exclusivo `Administrator`** | In: `UpdateEmployeePermissionsDto` / Out: `EmployeeDetailDto` | `200`, `400`, `403`, `404`, `409` |
| `GET` | `/api/admin/administrators` | Listar cuentas de administrador | **Exclusivo `Administrator`** | Out: `AdministratorDto[]` | `200`, `403` |
| `POST` | `/api/admin/administrators` | Crear cuenta de administrador | **Exclusivo `Administrator`** | In: `CreateAdministratorDto` / Out: `AdministratorDto` | `201`, `400`, `403`, `409` |
| `PATCH` | `/api/admin/administrators/{id}/status` | Activar/desactivar administrador (protege último activo) | **Exclusivo `Administrator`** | In: `SetActiveStatusDto` / Out: `AdministratorDto` | `200`, `403`, `404`, `409` |
| `GET` | `/api/admin/audit-logs` | Consultar historial inmutable de auditoría | **Exclusivo `Administrator`** | Query: fechas, actor, entidad, acción / Out: `PagedResult<AuditLogDto>` | `200`, `403` |

---

## 10. Dashboard y Reportes (`/api/analytics`, `/api/reports`)

| Método | Ruta | Propósito | Actor / Permiso | DTO Entrada / Salida conceptual | Códigos HTTP |
|---|---|---|---|---|---|
| `GET` | `/api/analytics/dashboard` | KPIs, ventas/ingresos, conversión e inventario por estado | **Exclusivo `Administrator`** | Query: `fromUtc`, `toUtc` / Out: `DashboardAnalyticsDto` | `200`, `400`, `403` |
| `GET` | `/api/analytics/sales-series` | Series temporales (diarias, mensuales, anuales) | **Exclusivo `Administrator`** | Query: `granularity=daily\|monthly\|annual`, rango / Out: `SalesSeriesPointDto[]` | `200`, `400`, `403` |
| `GET` | `/api/analytics/top-visited` | Ranking de vehículos más visitados | **Exclusivo `Administrator`** | Query: rango + `limit` / Out: `TopVisitedVehicleDto[]` | `200`, `400`, `403` |
| `GET` | `/api/analytics/top-selling` | Ranking de vehículos/modelos más vendidos | **Exclusivo `Administrator`** | Query: rango + `limit` / Out: `TopSellingVehicleDto[]` | `200`, `400`, `403` |
| `GET` | `/api/reports/{reportType}` | Consultar reporte tabular paginado | **Exclusivo `Administrator`** | Query: filtros + rango / Out: `PagedResult<ReportRowDto>` | `200`, `400`, `403` |
| `GET` | `/api/reports/{reportType}/export` | Descargar reporte CSV sanitizado | **Exclusivo `Administrator`** | Query: filtros + rango / Out: `text/csv; charset=utf-8` | `200`, `400`, `403` |
