# Reglas de Negocio — AutoDealership

Este documento formaliza las reglas de negocio invariantes de **AutoDealership**. Todas estas reglas se hacen cumplir en las capas `Domain` y `Application` del backend y, cuando corresponde, se respaldan con restricciones físicas en SQL Server.

---

## 1. Reglas de Inventario (`RN-INV-*`)

### Modelo conceptual de vehículos
El dominio separa estrictamente tres conceptos para cumplir 3FN y evitar duplicación de datos técnicos:

`Brand` (Marca) → `VehicleModel` (Modelo técnico) → `VehicleUnit` (Automóvil físico individual)

- **`RN-INV-01` (Identidad física única)**: Cada `VehicleUnit` representa un automóvil físico real e irrepetible identificado por un **`VIN` único** (normalizado, sin duplicados en SQL Server), con su propio kilometraje, color, año, precio de lista, estado operativo y galería fotográfica propia.
- **`RN-INV-02` (Estados del inventario y visibilidad pública)**:

| Estado (`VehicleUnitStatus`) | Visible en catálogo público | Etiqueta visual | Permite nuevas cotizaciones | Permite registrar venta |
|---|---|---|---|---|
| `Available` | Sí | Disponible | **Sí** | **Sí** |
| `Reserved` | **Sí** | **"Reservado"** | **No** | **Sí** (cliente/cotización correspondiente) |
| `Sold` | No (no aparece como disponible) | N/A | **No** | **No** |
| `Inactive` | No (oculto del catálogo público) | N/A | **No** | **No** |

- **`RN-INV-03` (Transiciones permitidas de inventario)**:
  - Toda nueva `VehicleUnit` nace en estado `Inactive`.
  - Desde `Inactive` → `Available` *(únicamente si existen al menos 3 fotografías válidas, cargadas en Azure Blob Storage y confirmadas en SQL Server — ver `RN-IMG-02`)*.
  - Desde `Available` → `Reserved` *(exclusivamente manual — ver `RN-INV-06`)*, `Inactive` o `Sold` *(únicamente vía módulo de Ventas)*.
  - Desde `Reserved` → `Available`, `Inactive` o `Sold` *(únicamente vía módulo de Ventas)*.
  - Desde `Sold` → **inmutable**; únicamente puede cambiar a `Available` o `Inactive` mediante una **anulación de venta ejecutada por `Administrator`**.
- **`RN-INV-04` (Invariantes numéricas y moneda `CRC`)**: El precio de lista se expresa exclusivamente en **`CRC` (Colón costarricense)** con precisión decimal exacta (prohibido usar punto flotante) y debe ser estrictamente mayor a `0`; el kilometraje debe ser mayor o igual a `0`; el año debe encontrarse dentro de un rango válido.
- **`RN-INV-05` (Inmutabilidad comercial de unidades vendidas)**: Una unidad en estado `Sold` no puede editarse en sus atributos comerciales ni eliminarse físicamente.
- **`RN-INV-06` (Reserva manual de vehículos)**:
  - **Regla**: La transición `Available → Reserved` es **exclusivamente manual**. Aprobar una cotización **NO** reserva automáticamente el vehículo.
  - **Actor autorizado**: `Employee` con permiso `Inventory.Manage` o `Administrator`.
  - **Precondiciones**: La `VehicleUnit` debe encontrarse en estado `Available` y el cliente debe enviar el `RowVersion` vigente.
  - **Validaciones**: Verificar permiso en backend, estado actual `Available` y coincidencia de `RowVersion`.
  - **Transición y auditoría**: En una misma transacción se actualiza `VehicleUnit.Status = Reserved` y se inserta un registro en `AuditLogs` (actor, fecha UTC, unidad, transición `Available → Reserved`).
  - **Concurrencia**: Si otro empleado modificó o vendió la unidad simultáneamente, EF Core detecta conflicto de `RowVersion` y responde `409 Conflict`.

---

## 2. Reglas de Cotizaciones (`RN-COT-*`)

### Ciclo de vida y estados (`QuotationStatus`)
Estados definidos: `Pending`, `InReview`, `Quoted`, `Approved`, `Rejected`, `ConvertedToSale`, `Expired`, `Cancelled`.

```mermaid
stateDiagram-v2
    [*] --> Pending : Customer solicita cotización
    Pending --> InReview : Employee asigna/revisa
    Pending --> Cancelled : Customer cancela / Venta a otro cliente
    InReview --> Quoted : Employee emite oferta y vigencia
    InReview --> Rejected : Employee rechaza
    InReview --> Cancelled : Customer cancela / Venta a otro cliente
    Quoted --> Approved : Confirmación comercial
    Quoted --> Rejected : Rechazo comercial
    Quoted --> Expired : Vence ValidUntilUtc
    Quoted --> Cancelled : Customer cancela / Venta a otro cliente
    Approved --> ConvertedToSale : Registro de venta atómica
    Approved --> Cancelled : Cancelación / Venta incompatible
    Approved --> Expired : Vence ValidUntilUtc
```

- **`RN-COT-01` (Disponibilidad obligatoria)**: Solo se pueden crear cotizaciones sobre unidades en estado `Available`. Las unidades `Reserved`, `Sold` o `Inactive` rechazan nuevas cotizaciones (`409 Conflict`).
- **`RN-COT-02` (Unicidad de cotización activa)**: Un `Customer` no puede mantener más de una cotización abierta (`Pending`, `InReview`, `Quoted` o `Approved`) simultáneamente sobre la misma `VehicleUnit`.
- **`RN-COT-03` (Aislamiento estricto por cliente)**: Un `Customer` solo puede consultar o cancelar sus propias cotizaciones. Cualquier intento de lectura o modificación sobre cotizaciones de otro cliente debe ser bloqueado en el backend.
- **`RN-COT-04` (Transiciones válidas)**: Ninguna cotización en estado terminal (`ConvertedToSale`, `Rejected`, `Expired`, `Cancelled`) puede reactivarse ni cancelarse nuevamente.
- **`RN-COT-05` (Vigencia de 15 días calendario y cierre automático por venta)**:
  - Toda cotización tiene una vigencia estándar de **15 días calendario** calculados desde su fecha de creación en UTC: `ValidUntilUtc = CreatedAtUtc.AddDays(15)`.
  - Una cotización se considera **expirada** cuando `ValidUntilUtc < UtcNow`.
  - La vigencia se verifica obligatoriamente en el backend tanto al **consultar** como al **ejecutar operaciones** (responder, aprobar, cancelar o convertir a venta), sin depender exclusivamente de un proceso programado.
  - En la interfaz de usuario y reportes, `ValidUntilUtc` se convierte desde UTC para presentarse en la zona horaria **`America/Costa_Rica`** (`es-CR`).
  - Si la `VehicleUnit` asociada se vende, todas las demás cotizaciones abiertas para esa unidad pasan automáticamente a `Cancelled` dentro de la misma transacción de venta.

---

## 3. Reglas de Ventas (`RN-VEN-*`)

- **`RN-VEN-01` (Atomicidad transaccional)**: Toda venta debe asociarse obligatoriamente a una `VehicleUnit` física en estado `Available` o `Reserved` y ejecutarse en una **única transacción de base de datos** (envuelta en `CreateExecutionStrategy().ExecuteAsync`):
  1. Verificar estado vigente y `RowVersion` de la `VehicleUnit`.
  2. Insertar registro `Sale` en estado `Completed` con folio único y fecha UTC.
  3. Cambiar `VehicleUnit.Status` a `Sold`.
  4. Si proviene de una cotización válida y no expirada, cambiar dicha cotización a `ConvertedToSale`.
  5. Cancelar las demás cotizaciones abiertas sobre esa misma `VehicleUnit`.
  6. Registrar evento en `AuditLogs`.
- **`RN-VEN-02` (Prevención de doble venta)**: Es imposible vender simultáneamente la misma unidad a dos clientes. Además del control de concurrencia `RowVersion`, SQL Server aplicará un índice único filtrado que permite **a lo sumo una venta en estado `Completed` por `VehicleUnitId`**.
- **`RN-VEN-03` (Integridad financiera)**: El precio final debe ser estrictamente mayor a `0`, el descuento no puede ser negativo ni superar el precio base, y el registro de venta almacena el *snapshot* del precio pactado para que futuros cambios de catálogo no alteren ventas históricas.
- **`RN-VEN-04` (No eliminación física y exclusividad de anulación)**: Las ventas **nunca se eliminan físicamente**. La anulación de una venta es una operación **estrictamente exclusiva de `Administrator`** (no asignable a empleados), requiere un motivo obligatorio, registra fecha UTC y administrador responsable, conserva el registro original en estado `Cancelled`, impide anulaciones duplicadas y genera registro en auditoría.
- **`RN-VEN-05` (Restauración segura de inventario al anular)**: Antes de restaurar la `VehicleUnit` a `Available` o `Inactive` durante una anulación, la transacción debe verificar que no exista otra operación incompatible sobre esa unidad (por ejemplo, otra venta `Completed` activa o un cambio concurrente de `RowVersion`).

---

## 4. Reglas de Concurrencia (`RN-CON-*`)

- **`RN-CON-01` (Concurrencia optimista con `RowVersion`)**: Las entidades críticas sometidas a contención (`VehicleUnit`, `Quotation` y `Sale`) incorporan una columna `RowVersion` (`rowversion`/`timestamp` en SQL Server) configurada como token de concurrencia en EF Core.
- **`RN-CON-02` (Manejo determinista de conflictos)**:
  - Toda operación de mutación sensible recibe el `RowVersion` esperado desde el cliente (o lo verifica dentro de la transacción de venta).
  - Si otro proceso modificó la entidad primero, EF Core lanza `DbUpdateConcurrencyException`.
  - Si había una transacción activa, se ejecuta `Rollback` inmediato.
  - El middleware global traduce el conflicto a **`409 Conflict`** en formato RFC 7807 (`application/problem+json`) con un código claro (ej. `CONCURRENCY_CONFLICT`), instruyendo al frontend a recargar el estado más reciente antes de reintentar.

---

## 5. Reglas de Fotografías (`RN-IMG-*`)

- **`RN-IMG-01` (Prohibición de binarios en SQL Server)**: Ningún archivo binario de imagen se almacena en SQL Server. Los archivos residen exclusivamente en **Azure Blob Storage** (emulado con Azurite en local) y SQL Server guarda únicamente referencias y metadatos (`BlobName`, `BlobUrl`, `ContentType`, `SizeBytes`, `IsPrimary`, `SortOrder`, `UploadedAtUtc`).
- **`RN-IMG-02` (Mínimo obligatorio de 3 fotografías confirmadas para publicar)**:
  - Toda `VehicleUnit` debe contar con **al menos 3 fotografías válidas, cargadas correctamente en Azure Blob Storage y asociadas/confirmadas en SQL Server** antes de poder pasar al estado `Available` (límite máximo configurable, propuesta inicial: 15 fotografías por unidad).
  - La verificación es estrictamente en el **backend**, distinguiendo tres estados que jamás deben confundirse:
    1. *Seleccionadas en el frontend*: archivos elegidos en el navegador (no cuentan para publicación).
    2. *Cargadas en Azure Blob Storage*: binario subido al contenedor de blobs (insuficiente sin confirmación en BD).
    3. *Asociadas y confirmadas en SQL Server*: registros persistidos en `VehicleImages` vinculados a la `VehicleUnit` tras carga exitosa en Blob Storage (única fuente válida para cumplir el mínimo de 3 fotografías).
  - Si se elimina una fotografía de una unidad `Available` y el conteo confirmado cae por debajo de 3, el backend debe impedir la eliminación o exigir pasar primero la unidad a `Inactive`.
- **`RN-IMG-03` (Imagen principal única)**: Cada vehículo puede tener **como máximo una** fotografía con `IsPrimary = true`, respaldado en aplicación e índice único filtrado en SQL Server.
- **`RN-IMG-04` (Validación de archivos y prevención de huérfanos)**: Se valida extensión, tipo MIME (`image/jpeg`, `image/png`, `image/webp`), firma binaria (*magic bytes*) y tamaño máximo antes de subir a Blob Storage. Si falla el guardado de metadatos en SQL Server tras subir el archivo, se ejecuta compensación eliminando el blob recién cargado.

---

## 6. Reglas de Moneda, Seguridad, Clientes, Empleados, Analítica y Auditoría

- **`RN-MON-01` (Moneda única `CRC` y precisión decimal exacta)**:
  - La moneda oficial y única del MVP es **`CRC` — Colón costarricense**.
  - Todos los precios de vehículos, cotizaciones, descuentos, ventas, ingresos del dashboard y reportes se expresan exclusivamente en `CRC`; no se implementa conversión ni multimoneda en el MVP.
  - Todo importe monetario debe almacenarse y calcularse usando tipos decimales exactos (`decimal` en C# y `DECIMAL(18,2)` en SQL Server). Está **estrictamente prohibido** usar tipos de punto flotante (`float`, `double`) para representar dinero.
- **`RN-SEG-01` a `RN-SEG-09`**: Contraseñas hasheadas con Identity; correo único; autorregistro exclusivo `Customer`; usuarios inactivos bloqueados con revocación de tokens; Access Token de **15 min** solo en memoria y Refresh Token de **7 días** solo en cookie `HttpOnly` con rotación y detección de reutilización; *lockout* de **5 intentos fallidos / 15 minutos** vía ASP.NET Core Identity; CSRF Signed Double-Submit + validación de `Origin`/`Referer`; autorización granular en backend para los 9 permisos de `Employee`; exclusividad de `Administrator` en anulación de ventas, gestión de empleados/usuarios/administradores/roles/permisos, dashboard, reportes y auditoría; **`RN-SEG-09` (Recuperación de contraseña)**: tokens seguros con expiración vía SMTP (Mailpit en local / SMTP seguro en producción), sin revelar si el correo existe, sin registrar tokens en logs, invalidando tokens usados/expirados y protegiendo los endpoints contra abuso (*rate limiting*).
- **`RN-CLI-01` y `RN-EMP-01`**: Clientes y empleados con historial comercial (cotizaciones o ventas) nunca se eliminan físicamente; solo desactivación lógica (`IsActive = false`).
- **`RN-ANA-01` a `RN-ANA-03`**: Visitas (`VehicleVisits`), cotizaciones (`Quotations`) y ventas (`Sales`) son métricas independientes y jamás se mezclan; ingresos y unidades vendidas contabilizan únicamente ventas `Completed` en `CRC`; exportaciones CSV sanitizadas contra inyección de fórmulas y fechas presentadas en `America/Costa_Rica`.
- **`RN-AUD-01` y `RN-AUD-02` (Auditoría inmutable desde la aplicación)**: Toda operación crítica inserta un registro en `AuditLogs` (en UTC, con actor, acción, entidad afectada y contexto sin contraseñas/tokens/secretos) dentro de la misma transacción; la aplicación no expone `UPDATE`/`DELETE` sobre `AuditLogs`, los permisos de BD restringen modificaciones/eliminaciones y la consulta es exclusiva de `Administrator`. *(Limitación técnica reconocida: esta inmutabilidad aplica a la aplicación y a su usuario de BD, pero no es absoluta frente a un administrador de infraestructura/DBA con privilegios superiores).*
