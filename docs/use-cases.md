# Especificación de Casos de Uso — AutoDealership

## 1. Diagrama general de casos de uso

```mermaid
flowchart LR
    Visitor["Visitante (No autenticado)"]
    Customer["Customer"]
    Employee["Employee"]
    Admin["Administrator"]

    subgraph Public["Portal y Catálogo Público"]
        UC_PUB_01["UC-PUB-01: Consultar catálogo y filtrar vehículos"]
        UC_PUB_02["UC-PUB-02: Ver detalle de vehículo y galería"]
        UC_PUB_03["UC-PUB-03: Registrarse como cliente"]
    end

    subgraph CustomerOps["Operaciones de Customer"]
        UC_CUS_01["UC-CUS-01: Iniciar y cerrar sesión"]
        UC_CUS_02["UC-CUS-02: Administrar perfil y contraseña"]
        UC_CUS_03["UC-CUS-03: Solicitar cotización de vehículo"]
        UC_CUS_04["UC-CUS-04: Consultar y cancelar mis cotizaciones"]
    end

    subgraph EmployeeOps["Operaciones de Employee (según permisos)"]
        UC_EMP_01["UC-EMP-01: Gestionar clientes"]
        UC_EMP_02["UC-EMP-02: Gestionar inventario de vehículos"]
        UC_EMP_03["UC-EMP-03: Gestionar galería de imágenes"]
        UC_EMP_04["UC-EMP-04: Atender y responder cotizaciones"]
        UC_EMP_05["UC-EMP-05: Registrar venta de vehículo"]
    end

    subgraph AdminOps["Operaciones de Administrator"]
        UC_ADM_01["UC-ADM-01: Gestionar empleados y permisos"]
        UC_ADM_02["UC-ADM-02: Gestionar administradores"]
        UC_ADM_03["UC-ADM-03: Anular venta registrada"]
        UC_ADM_04["UC-ADM-04: Consultar dashboard administrativo"]
        UC_ADM_05["UC-ADM-05: Generar y exportar reportes comerciales"]
    end

    Visitor --> UC_PUB_01
    Visitor --> UC_PUB_02
    Visitor --> UC_PUB_03

    Customer --> UC_PUB_01
    Customer --> UC_PUB_02
    Customer --> UC_CUS_01
    Customer --> UC_CUS_02
    Customer --> UC_CUS_03
    Customer --> UC_CUS_04

    Employee --> UC_CUS_01
    Employee --> UC_CUS_02
    Employee --> UC_EMP_01
    Employee --> UC_EMP_02
    Employee --> UC_EMP_03
    Employee --> UC_EMP_04
    Employee --> UC_EMP_05

    Admin --> UC_CUS_01
    Admin --> UC_EMP_01
    Admin --> UC_EMP_02
    Admin --> UC_EMP_03
    Admin --> UC_EMP_04
    Admin --> UC_EMP_05
    Admin --> UC_ADM_01
    Admin --> UC_ADM_02
    Admin --> UC_ADM_03
    Admin --> UC_ADM_04
    Admin --> UC_ADM_05
```

---

## 2. Casos de uso de Portal Público y Customer

### UC-PUB-01: Consultar catálogo y filtrar vehículos
- **Actor**: Visitante, Customer.
- **Descripción**: Permite explorar los vehículos disponibles en el concesionario aplicando búsqueda, filtros y ordenamiento paginado.
- **Precondiciones**: Existen vehículos registrados en estado `Available` o `Reserved`.
- **Flujo principal**:
  1. El actor accede a la sección de catálogo en el portal.
  2. El sistema carga la primera página de vehículos con su imagen principal, datos resumidos y etiqueta visual `"Reservado"` cuando corresponda.
  3. El actor aplica filtros (marca, modelo, año, rango de precio, transmisión, combustible) y/o criterio de ordenamiento.
  4. El sistema consulta la API con los parámetros de filtro y paginación.
  5. El sistema muestra los resultados coincidentes y el total de registros.
- **Flujos alternativos**:
  - **FA-1 (Sin resultados)**: Si ningún vehículo coincide con los filtros, el sistema muestra un estado vacío y la opción para limpiar filtros.
  - **FA-2 (Parámetros inválidos)**: Si el rango de precios o página es inválido, la API devuelve `400 Bad Request` y el frontend muestra el mensaje correspondiente.
- **Resultado esperado**: El actor visualiza una lista paginada y precisa de vehículos disponibles que cumplen sus criterios.

---

### UC-PUB-02: Ver detalle de vehículo y galería
- **Actor**: Visitante, Customer.
- **Descripción**: Permite consultar la ficha técnica completa de un vehículo y recorrer su galería de imágenes, registrando la visita con fines analíticos.
- **Precondiciones**: El vehículo existe y está disponible para consulta pública.
- **Flujo principal**:
  1. El actor selecciona un vehículo desde el catálogo o inicio.
  2. El sistema solicita el detalle completo del vehículo y los metadatos/URLs de sus imágenes ordenadas.
  3. Si el vehículo está en estado `Reserved`, el sistema muestra la etiqueta `"Reservado"` y deshabilita la opción de solicitar cotización.
  4. El sistema registra de forma asíncrona/controlada la visita (`Vehicle Visit`) aplicando deduplicación por sesión.
  5. El sistema presenta especificaciones técnicas, precio, estado y galería interactiva.
- **Flujos alternativos**:
  - **FA-1 (Vehículo inexistente o no público)**: Si el ID no existe o el vehículo está `Inactive`/`Sold`, la API responde `404 Not Found` y se redirige a una vista informativa.
  - **FA-2 (Sin imágenes cargadas)**: El sistema muestra una imagen de marcador de posición estándar.
- **Resultado esperado**: El actor consulta toda la información técnica/visual del vehículo y queda registrada su visita para analítica.

---

### UC-PUB-03: Registrarse como cliente
- **Actor**: Visitante.
- **Descripción**: Permite crear una cuenta de usuario con rol `Customer` y su perfil inicial de cliente.
- **Precondiciones**: El visitante no posee una cuenta registrada con el mismo correo electrónico.
- **Flujo principal**:
  1. El visitante accede al formulario de registro.
  2. Ingresa nombre, apellidos, correo electrónico, teléfono y contraseña cumpliendo la política de complejidad.
  3. El sistema valida los datos en frontend y backend (FluentValidation).
  4. Dentro de una transacción, el backend crea el `ApplicationUser` en Identity (contraseña hasheada), asigna el rol `Customer` y crea el registro `Customer` enlazado por `UserId`.
  5. El sistema emite la sesión inicial (o confirma el registro) y redirige al portal autenticado.
- **Flujos alternativos**:
  - **FA-1 (Correo duplicado)**: El backend devuelve `409 Conflict` indicando que el correo ya está registrado.
  - **FA-2 (Contraseña débil)**: El backend devuelve `400 Bad Request` con las reglas incumplidas.
- **Resultado esperado**: Se crea una cuenta segura de `Customer` lista para operar en el portal.

---

### UC-CUS-01: Iniciar y cerrar sesión
- **Actor**: Customer, Employee, Administrator.
- **Descripción**: Permite autenticarse para obtener acceso según rol/permisos y cerrar sesión revocando los tokens activos.
- **Precondiciones**: El usuario cuenta con una cuenta registrada y activa (`IsActive = true`).
- **Flujo principal**:
  1. El actor ingresa correo electrónico y contraseña en la vista de inicio de sesión.
  2. El backend valida credenciales mediante ASP.NET Core Identity y verifica que la cuenta esté activa y no bloqueada.
  3. El backend genera un `Access Token` JWT (con rol y permisos) y un `Refresh Token` persistido en BD y enviado en cookie `HttpOnly`.
  4. El frontend almacena el contexto de sesión en memoria y redirige según el rol del usuario.
  5. Al cerrar sesión, el frontend invoca el endpoint de logout, el backend revoca el `Refresh Token` y limpia la cookie.
- **Flujos alternativos**:
  - **FA-1 (Credenciales inválidas)**: El backend responde `401 Unauthorized` con mensaje genérico (sin revelar si el correo existe) e incrementa el contador de intentos fallidos.
  - **FA-2 (Cuenta bloqueada o inactiva)**: El backend responde `403 Forbidden` o `423 Locked` indicando que no es posible iniciar sesión.
  - **FA-3 (Expiración de Access Token)**: El cliente solicita automáticamente renovación mediante el endpoint de refresh antes de reintentar la petición.
- **Resultado esperado**: Sesión autenticada segura durante el uso y completamente revocada al cerrar sesión.

---

### UC-CUS-02: Administrar perfil y contraseña
- **Actor**: Customer, Employee, Administrator.
- **Descripción**: Permite consultar y actualizar datos personales propios y cambiar la contraseña de acceso.
- **Precondiciones**: El usuario está autenticado.
- **Flujo principal**:
  1. El actor accede a "Mi Perfil".
  2. El sistema carga sus datos actuales.
  3. El actor modifica campos permitidos (nombre, apellidos, teléfono, dirección) y guarda los cambios.
  4. El backend valida el DTO y actualiza los datos del perfil asociado al usuario autenticado.
  5. Para cambio de contraseña, el actor ingresa contraseña actual y nueva contraseña; Identity valida y actualiza el hash.
- **Flujos alternativos**:
  - **FA-1 (Contraseña actual incorrecta)**: El backend devuelve `400 Bad Request` y no modifica la contraseña.
  - **FA-2 (Error de validación)**: Se muestran los errores específicos por campo.
- **Resultado esperado**: Los datos de perfil o contraseña quedan actualizados de forma consistente y segura.

---

### UC-CUS-03: Solicitar cotización de vehículo
- **Actor**: Customer.
- **Descripción**: Permite a un cliente autenticado solicitar una cotización formal para un vehículo disponible.
- **Precondiciones**: El usuario está autenticado con rol `Customer`; el vehículo existe y está en estado `Available`.
- **Flujo principal**:
  1. Desde la ficha del vehículo, el cliente selecciona "Solicitar cotización".
  2. Completa los datos opcionales de la solicitud (tipo de pago deseado: contado/financiamiento, notas o preguntas).
  3. El backend verifica que el vehículo siga `Available` y que el cliente no tenga ya una cotización activa para esa misma unidad.
  4. El backend registra la cotización en estado `Pending` con fecha de creación y snapshot del precio de lista vigente.
  5. El sistema muestra la confirmación con el número de referencia de la cotización.
- **Flujos alternativos**:
  - **FA-1 (Usuario no autenticado)**: El portal redirige al inicio de sesión conservando la ruta del vehículo para continuar tras autenticarse.
  - **FA-2 (Vehículo ya no disponible)**: El backend responde `409 Conflict` indicando que el vehículo dejó de estar disponible.
  - **FA-3 (Cotización duplicada activa)**: El backend responde `409 Conflict` y el frontend ofrece ver la cotización existente.
- **Resultado esperado**: Se crea una solicitud de cotización en estado `Pending` visible para el cliente y el equipo de ventas.

---

### UC-CUS-04: Consultar y cancelar mis cotizaciones
- **Actor**: Customer.
- **Descripción**: Permite al cliente revisar el estado de sus cotizaciones solicitadas y cancelar aquellas que aún estén abiertas.
- **Precondiciones**: El usuario está autenticado como `Customer`.
- **Flujo principal**:
  1. El cliente accede a "Mis Cotizaciones".
  2. El sistema lista únicamente las cotizaciones pertenecientes al cliente autenticado, mostrando vehículo, estado, precio cotizado y fecha de vigencia.
  3. Si selecciona una cotización en estado `Pending`, `InReview` o `Quoted`, puede elegir "Cancelar solicitud".
  4. El backend verifica propiedad y transición válida de estado, cambiando la cotización a `Cancelled`.
- **Flujos alternativos**:
  - **FA-1 (Cotización ya convertida en venta o cerrada)**: La opción de cancelación no está permitida; si se intenta vía API, devuelve `409 Conflict`.
- **Resultado esperado**: El cliente mantiene visibilidad actualizada de sus solicitudes y puede desistir de cotizaciones abiertas.

---

## 3. Casos de uso de Employee

### UC-EMP-01: Gestionar clientes
- **Actor**: Employee (con `Customers.View` / `Customers.Manage`), Administrator.
- **Descripción**: Permite consultar el directorio de clientes, ver su historial comercial y registrar o actualizar datos de clientes.
- **Precondiciones**: El actor está autenticado y cuenta con el permiso correspondiente.
- **Flujo principal**:
  1. El actor accede al módulo de Clientes.
  2. Busca clientes por nombre, correo o teléfono y selecciona uno para ver su ficha (datos, cotizaciones, compras).
  3. Para alta o edición, completa el formulario de cliente y confirma.
  4. El backend valida unicidad de correo y formato de campos, guardando los cambios en `Customers` (y cuenta asociada si aplica).
- **Flujos alternativos**:
  - **FA-1 (Sin permiso suficiente)**: El backend devuelve `403 Forbidden`.
  - **FA-2 (Correo duplicado)**: El backend devuelve `409 Conflict`.
- **Resultado esperado**: Directorio de clientes actualizado con integridad referencial preservada.

---

### UC-EMP-02: Gestionar inventario de vehículos
- **Actor**: Employee (con `Inventory.View` / `Inventory.Manage`), Administrator.
- **Descripción**: Permite administrar catálogos maestros y crear, editar o cambiar el estado operativo de unidades físicas en inventario.
- **Precondiciones**: El actor está autenticado y posee `Inventory.Manage` (para escritura).
- **Flujo principal**:
  1. El actor accede al módulo de Inventario.
  2. Selecciona registrar una nueva unidad (o editar una existente no vendida).
  3. Ingresa o actualiza marca, modelo, categoría, año, VIN, color, kilometraje, transmisión, combustible, condición y precio de lista.
  4. El backend valida reglas de negocio (VIN único, precio > 0, concurrencia `RowVersion`) y persiste la unidad.
  5. El actor puede alternar estado entre `Available`, `Reserved` e `Inactive`.
- **Flujos alternativos**:
  - **FA-1 (VIN duplicado)**: El backend devuelve `409 Conflict`.
  - **FA-2 (Conflicto de concurrencia)**: Si otro usuario editó la unidad simultáneamente, el backend responde `409 Conflict` solicitando recargar los datos.
  - **FA-3 (Intento de editar vehículo vendido)**: El backend rechaza la modificación (`409 Conflict`).
- **Resultado esperado**: El inventario refleja fielmente las unidades físicas disponibles y sus atributos.

---

### UC-EMP-03: Gestionar galería de imágenes
- **Actor**: Employee (con `VehicleImages.Manage`), Administrator.
- **Descripción**: Permite subir imágenes de un vehículo a Azure Blob Storage, definir la imagen principal, reordenar y eliminar imágenes.
- **Precondiciones**: El vehículo existe y el actor posee `VehicleImages.Manage`.
- **Flujo principal**:
  1. Desde la gestión de un vehículo, el actor selecciona una o más imágenes para cargar.
  2. El backend valida tipo MIME, firma binaria, tamaño máximo y límite de imágenes por vehículo.
  3. El backend sube el archivo a Azure Blob Storage con un nombre único (`BlobName`).
  4. El backend guarda los metadatos en SQL Server (`VehicleImages`).
  5. El actor puede marcar una imagen como principal (`IsPrimary = true`), actualizar `SortOrder` o eliminarla (borrando el blob y el registro en BD).
- **Flujos alternativos**:
  - **FA-1 (Archivo no válido o excede tamaño)**: El backend rechaza el archivo (`400 Bad Request`) antes de tocar Azure Blob Storage.
  - **FA-2 (Fallo al guardar metadatos en SQL Server)**: El backend ejecuta una compensación eliminando el blob recién subido para evitar archivos huérfanos.
- **Resultado esperado**: Imágenes almacenadas en Azure Blob Storage y sincronizadas con sus metadatos en SQL Server.

---

### UC-EMP-04: Atender y responder cotizaciones
- **Actor**: Employee (con `Quotations.View` / `Quotations.Manage`), Administrator.
- **Descripción**: Permite tomar una cotización pendiente, evaluarla y emitir una respuesta comercial con precio, descuento y vigencia.
- **Precondiciones**: El actor posee `Quotations.Manage` y existe una cotización en estado `Pending` o `InReview`.
- **Flujo principal**:
  1. El actor abre la bandeja de cotizaciones y filtra las pendientes.
  2. Toma/asigna una cotización (transición a `InReview`).
  3. Registra el precio ofertado, descuento (si aplica), notas comerciales y fecha de vencimiento (`ValidUntilUtc`).
  4. El backend valida el monto y transición de estado, actualizando la cotización a `Quoted` (o `Approved` / `Rejected` según avance comercial).
- **Flujos alternativos**:
  - **FA-1 (Vehículo vendido antes de responder)**: El sistema impide aprobar/cotizar y marca la cotización como `Cancelled`/`Expired`.
  - **FA-2 (Transición de estado inválida)**: El backend responde `409 Conflict`.
- **Resultado esperado**: La cotización queda formalmente atendida y visible para el cliente con su oferta y vigencia.

---

### UC-EMP-05: Registrar venta de vehículo
- **Actor**: Employee (con `Sales.Create`), Administrator.
- **Descripción**: Formaliza la venta de un vehículo de forma atómica, actualizando inventario y cotizaciones relacionadas.
- **Precondiciones**: El actor posee `Sales.Create`; el cliente existe; el vehículo está en estado `Available` o `Reserved`.
- **Flujo principal**:
  1. El actor inicia el registro de venta desde una cotización aprobada o seleccionando cliente y vehículo disponible.
  2. Ingresa precio final, descuento aplicado, método de pago y observaciones.
  3. El backend inicia una transacción explícita en SQL Server:
     - Verifica estado del vehículo y `RowVersion`.
     - Crea el registro `Sale` con folio único y estado `Completed`.
     - Cambia el vehículo a `Sold`.
     - Si hay cotización origen, la cambia a `ConvertedToSale`.
     - Cancela las demás cotizaciones abiertas sobre esa misma unidad.
  4. Confirma la transacción (`Commit`) y devuelve el comprobante de venta.
- **Flujos alternativos**:
  - **FA-1 (Conflicto de concurrencia / vehículo ya vendido)**: La transacción hace `Rollback` y la API devuelve `409 Conflict`.
  - **FA-2 (Cotización expirada o no coincide con vehículo/cliente)**: El backend rechaza la operación (`400 Bad Request` o `409 Conflict`).
- **Resultado esperado**: Venta registrada de forma atómica, vehículo marcado como `Sold` y consistencia total en cotizaciones.

---

## 4. Casos de uso de Administrator

### UC-ADM-01: Gestionar empleados y permisos
- **Actor**: Administrator.
- **Descripción**: Permite dar de alta empleados, editar su información laboral, activar/desactivar cuentas y configurar sus permisos granulares.
- **Precondiciones**: El actor está autenticado con rol `Administrator`.
- **Flujo principal**:
  1. El administrador accede al módulo de Empleados.
  2. Crea un nuevo empleado (datos personales, correo, cargo, código de empleado y permisos iniciales) o selecciona uno existente.
  3. El backend crea/actualiza la cuenta en Identity (rol `Employee`), el perfil en `Employees` y los *claims* de permisos autorizados dentro de una transacción.
  4. Si desactiva al empleado, el backend revoca inmediatamente sus *Refresh Tokens*.
- **Flujos alternativos**:
  - **FA-1 (Permiso desconocido)**: El backend valida contra el catálogo oficial de permisos y rechaza valores inválidos (`400 Bad Request`).
  - **FA-2 (Correo o código de empleado duplicado)**: Devuelve `409 Conflict`.
- **Resultado esperado**: Empleados correctamente aprovisionados y con principio de mínimo privilegio aplicado.

---

### UC-ADM-02: Gestionar administradores
- **Actor**: Administrator.
- **Descripción**: Permite crear y administrar cuentas con rol `Administrator` protegiendo la continuidad administrativa del sistema.
- **Precondiciones**: El actor está autenticado con rol `Administrator`.
- **Flujo principal**:
  1. El administrador accede a la sección de Administradores.
  2. Crea una nueva cuenta de administrador o actualiza el estado de una cuenta existente.
  3. El backend verifica que la operación no deje al sistema sin administradores activos ni desactive la propia sesión actual.
  4. Persiste el cambio y registra auditoría.
- **Flujos alternativos**:
  - **FA-1 (Intento de desactivar al último administrador o a sí mismo)**: El backend bloquea la operación con `409 Conflict`.
- **Resultado esperado**: Control seguro sobre cuentas privilegiadas sin riesgo de bloqueo del sistema.

---

### UC-ADM-03: Anular venta registrada
- **Actor**: Administrator.
- **Descripción**: Permite anular una venta completada ante devolución o error operativo grave, conservando el historial y restaurando el estado del vehículo.
- **Precondiciones**: El actor es `Administrator` y la venta existe en estado `Completed`.
- **Flujo principal**:
  1. El administrador selecciona la venta y solicita su anulación indicando motivo obligatorio y nuevo estado del vehículo (`Available` o `Inactive`).
  2. Dentro de una transacción, el backend marca la venta como `Cancelled`, registra motivo, usuario y fecha de anulación, y actualiza el estado del vehículo.
- **Flujos alternativos**:
  - **FA-1 (Venta ya anulada)**: El backend responde `409 Conflict`.
- **Resultado esperado**: Trazabilidad financiera preservada sin borrado físico y estado de inventario corregido.

---

### UC-ADM-04: Consultar dashboard administrativo
- **Actor**: Administrator.
- **Descripción**: Visualizar indicadores clave y gráficos comerciales interactivos del concesionario.
- **Precondiciones**: El actor está autenticado con rol `Administrator`.
- **Flujo principal**:
  1. El administrador accede al Dashboard.
  2. Selecciona un rango de fechas (por defecto, mes/trimestre actual).
  3. El backend ejecuta consultas agregadas de solo lectura sobre ventas, cotizaciones, inventario y visitas de vehículos.
  4. El frontend renderiza tarjetas KPI y gráficos con Recharts (tendencia de ventas, conversión, top vehículos visitados, desempeño por vendedor).
- **Flujos alternativos**:
  - **FA-1 (Sin datos en el período)**: Los KPIs muestran `0` y los gráficos muestran estado vacío limpio.
- **Resultado esperado**: Visión ejecutiva precisa del rendimiento comercial para toma de decisiones.

---

### UC-ADM-05: Generar y exportar reportes comerciales
- **Actor**: Administrator.
- **Descripción**: Consultar reportes detallados por período y exportarlos en formato CSV para análisis externo.
- **Precondiciones**: El actor está autenticado con rol `Administrator`.
- **Flujo principal**:
  1. El administrador selecciona el tipo de reporte (Ventas, Embudo de Cotizaciones, Antigüedad de Inventario, Visitas vs. Conversión) y aplica filtros de fecha/marca/vendedor.
  2. El backend devuelve los resultados paginados en pantalla.
  3. El administrador selecciona "Exportar CSV".
  4. El backend genera el archivo CSV sanitizado y lo envía como descarga.
- **Flujos alternativos**:
  - **FA-1 (Rango de fechas inválido o demasiado amplio)**: El backend devuelve `400 Bad Request` indicando el rango permitido.
- **Resultado esperado**: Reportes comerciales consistentes, trazables y seguros para descarga.
