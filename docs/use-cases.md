# Especificación de Casos de Uso — AutoDealership

## 1. Diagrama de casos de uso generales

```mermaid
flowchart LR
    Visitor["Visitante (No autenticado)"]
    Customer["Customer"]
    Employee["Employee"]
    Admin["Administrator"]

    subgraph Portal["Portal Público y Cuenta"]
        UC_CUS_01["UC-CUS-01: Explorar y filtrar catálogo público"]
        UC_CUS_02["UC-CUS-02: Consultar detalle y galería de vehículo"]
        UC_CUS_03["UC-CUS-03: Registrarse e iniciar/cerrar sesión"]
        UC_CUS_04["UC-CUS-04: Administrar perfil propio y contraseña"]
        UC_CUS_05["UC-CUS-05: Solicitar cotización de vehículo"]
        UC_CUS_06["UC-CUS-06: Consultar y cancelar mis cotizaciones"]
        UC_CUS_07["UC-CUS-07: Recuperar contraseña por correo electrónico"]
    end

    subgraph Operations["Panel Administrativo — Operación (según permisos)"]
        UC_EMP_01["UC-EMP-01: Gestionar clientes"]
        UC_EMP_02["UC-EMP-02: Administrar marcas y modelos"]
        UC_EMP_03["UC-EMP-03: Gestionar unidades físicas de inventario"]
        UC_EMP_04["UC-EMP-04: Administrar galería de fotografías"]
        UC_EMP_05["UC-EMP-05: Atender y responder cotizaciones"]
        UC_EMP_06["UC-EMP-06: Registrar y consultar ventas"]
    end

    subgraph Governance["Panel Administrativo — Exclusivo Administrator"]
        UC_ADM_01["UC-ADM-01: Gestionar empleados"]
        UC_ADM_02["UC-ADM-02: Administrar permisos granulares"]
        UC_ADM_03["UC-ADM-03: Gestionar administradores"]
        UC_ADM_04["UC-ADM-04: Anular venta registrada"]
        UC_ADM_05["UC-ADM-05: Consultar dashboard administrativo"]
        UC_ADM_06["UC-ADM-06: Generar y exportar reportes comerciales"]
        UC_ADM_07["UC-ADM-07: Consultar historial de auditoría"]
    end

    Visitor --> UC_CUS_01
    Visitor --> UC_CUS_02
    Visitor --> UC_CUS_03
    Visitor --> UC_CUS_07

    Customer --> UC_CUS_01
    Customer --> UC_CUS_02
    Customer --> UC_CUS_03
    Customer --> UC_CUS_04
    Customer --> UC_CUS_05
    Customer --> UC_CUS_06
    Customer --> UC_CUS_07

    Employee --> UC_CUS_03
    Employee --> UC_CUS_04
    Employee --> UC_CUS_07
    Employee --> UC_EMP_01
    Employee --> UC_EMP_02
    Employee --> UC_EMP_03
    Employee --> UC_EMP_04
    Employee --> UC_EMP_05
    Employee --> UC_EMP_06

    Admin --> UC_CUS_03
    Admin --> UC_CUS_04
    Admin --> UC_CUS_07
    Admin --> UC_EMP_01
    Admin --> UC_EMP_02
    Admin --> UC_EMP_03
    Admin --> UC_EMP_04
    Admin --> UC_EMP_05
    Admin --> UC_EMP_06
    Admin --> UC_ADM_01
    Admin --> UC_ADM_02
    Admin --> UC_ADM_03
    Admin --> UC_ADM_04
    Admin --> UC_ADM_05
    Admin --> UC_ADM_06
    Admin --> UC_ADM_07
```

---

## 2. Diagrama de interacciones principales entre actores y sistema

```mermaid
sequenceDiagram
    actor C as Customer
    actor E as Employee
    actor A as Administrator
    participant SYS as AutoDealership (SPA + API + SQL + Blob)

    C->>SYS: Explora catálogo (Available / Reserved) y abre ficha
    SYS-->>C: Muestra ficha, galería y registra VehicleVisit
    C->>SYS: Inicia sesión y solicita cotización sobre unidad Available
    SYS-->>C: Crea Quotation (Pending)

    E->>SYS: Toma y responde cotización (Quotations.Manage)
    SYS-->>E: Actualiza Quotation (Quoted / Approved)
    E->>SYS: Registra venta transaccional (Sales.Create + RowVersion)
    SYS-->>E: Crea Sale (Completed), marca VehicleUnit = Sold y cierra cotizaciones

    A->>SYS: Consulta Dashboard, Reportes y Auditoría
    SYS-->>A: Entrega KPIs, rankings y bitácora inmutable
    opt Anulación excepcional
        A->>SYS: Anula Sale con motivo obligatorio
        SYS-->>A: Sale = Cancelled, registra auditoría y restaura inventario si es compatible
    end
```

---

## 3. Casos de uso — Customer (y Visitante)

### `UC-CUS-01`: Explorar y filtrar catálogo público
- **Actor**: Visitante, Customer.
- **Objetivo**: Localizar vehículos de interés aplicando búsqueda, filtros y ordenamiento paginado.
- **Precondiciones**: Existen unidades en inventario con estado `Available` o `Reserved`.
- **Flujo principal**:
  1. El actor ingresa al portal público y accede al catálogo.
  2. El sistema consulta la primera página de vehículos con imagen principal, precio, especificaciones resumidas y etiqueta `"Reservado"` para las unidades `Reserved`.
  3. El actor aplica filtros (marca, modelo, categoría, año, rango de precio, transmisión, combustible) y ordenamiento.
  4. El sistema devuelve el conjunto paginado actualizado.
- **Alternativas y excepciones**:
  - **A1**: Sin coincidencias → muestra estado vacío y botón para limpiar filtros.
  - **E1**: Rango de precios o página inválida → `400 Bad Request` (`ProblemDetails`).
- **Postcondiciones**: El actor visualiza únicamente vehículos `Available` y `Reserved` (nunca `Sold` ni `Inactive`).

### `UC-CUS-02`: Consultar detalle y galería de vehículo
- **Actor**: Visitante, Customer.
- **Objetivo**: Revisar especificaciones técnicas completas y fotografías de una unidad física.
- **Precondiciones**: La unidad existe y está en estado `Available` o `Reserved`.
- **Flujo principal**:
  1. El actor selecciona un vehículo del catálogo.
  2. El sistema carga la ficha técnica y las fotografías ordenadas desde Azure Blob Storage.
  3. El sistema registra una visita (`VehicleVisit`) aplicando deduplicación por sesión.
  4. Si la unidad está `Available`, habilita la acción "Solicitar cotización"; si está `Reserved`, muestra etiqueta `"Reservado"` y deshabilita cotización.
- **Alternativas y excepciones**:
  - **E1**: Unidad inexistente, `Sold` o `Inactive` → `404 Not Found`.
  - **A1**: Sin fotografías → muestra imagen de marcador de posición.
- **Postcondiciones**: Visita registrada para analítica sin duplicación artificial.

### `UC-CUS-03`: Registrarse e iniciar/cerrar sesión
- **Actor**: Visitante, Customer, Employee, Administrator.
- **Objetivo**: Crear cuenta de cliente, autenticarse de forma segura y revocar la sesión al salir.
- **Precondiciones**: Para registro, el correo no debe existir; para login, la cuenta debe estar activa y no bloqueada.
- **Flujo principal**:
  1. En registro, el visitante envía datos personales y contraseña → el backend crea usuario Identity con rol `Customer` y perfil `Customer` en transacción.
  2. En inicio de sesión, el usuario envía credenciales → el backend valida y entrega JWT en memoria + Refresh Token en cookie `HttpOnly` + cookie CSRF firmada.
  3. Al recargar la página, la SPA realiza *silent refresh* contra `/api/auth/refresh`.
  4. En cierre de sesión, se revoca el Refresh Token en BD y se limpian cookies.
- **Alternativas y excepciones**:
  - **E1**: Correo duplicado en registro → `409 Conflict`.
  - **E2**: Credenciales inválidas → `401 Unauthorized` e incremento de contador de *lockout*.
  - **E3**: Reutilización de Refresh Token revocado → revocación total de la familia de sesión y `401 Unauthorized`.
- **Postcondiciones**: Sesión autenticada con tokens seguros o completamente revocada tras logout.

### `UC-CUS-04`: Administrar perfil propio y contraseña
- **Actor**: Customer, Employee, Administrator.
- **Objetivo**: Mantener actualizados los datos personales propios y la contraseña.
- **Precondiciones**: Usuario autenticado.
- **Flujo principal**:
  1. El actor accede a su perfil y visualiza sus datos actuales.
  2. Edita campos permitidos o solicita cambio de contraseña ingresando la contraseña actual y la nueva.
  3. El backend valida y guarda los cambios.
- **Alternativas y excepciones**:
  - **E1**: Contraseña actual incorrecta → `400 Bad Request`.
  - **E2**: Validación de campos fallida → `400 Bad Request` con detalle por campo.
- **Postcondiciones**: Perfil o hash de contraseña actualizados sin modificar roles ni permisos.

### `UC-CUS-05`: Solicitar cotización de vehículo
- **Actor**: Customer.
- **Objetivo**: Registrar una solicitud formal de cotización para un vehículo disponible.
- **Precondiciones**: Usuario autenticado como `Customer`; vehículo en estado `Available`; sin cotización activa previa del mismo cliente para esa unidad.
- **Flujo principal**:
  1. Desde la ficha del vehículo, el cliente hace clic en "Solicitar cotización".
  2. Ingresa preferencia de pago y comentarios.
  3. El backend valida estado `Available` y unicidad activa, creando la `Quotation` en estado `Pending`.
- **Alternativas y excepciones**:
  - **A1**: Usuario no autenticado → redirige a login conservando retorno a la ficha.
  - **E1**: Vehículo cambió a `Reserved`/`Sold`/`Inactive` → `409 Conflict`.
  - **E2**: Cliente ya tiene cotización activa para esa unidad → `409 Conflict`.
- **Postcondiciones**: Cotización `Pending` creada y visible para el cliente y el equipo comercial.

### `UC-CUS-06`: Consultar y cancelar mis cotizaciones
- **Actor**: Customer.
- **Objetivo**: Dar seguimiento a sus cotizaciones (con precios en `CRC` y vigencia de 15 días presentada en `America/Costa_Rica`) y cancelar solicitudes aún abiertas.
- **Precondiciones**: Usuario autenticado como `Customer`.
- **Flujo principal**:
  1. El cliente abre "Mis Cotizaciones".
  2. El sistema lista exclusivamente las cotizaciones del cliente autenticado, evaluando vigencia en tiempo real (`ValidUntilUtc < UtcNow` → `Expired`).
  3. Si elige cancelar una cotización abierta y vigente (`Pending`, `InReview`, `Quoted`), el backend valida propiedad y cambia el estado a `Cancelled`.
- **Alternativas y excepciones**:
  - **E1**: Intento de ver/cancelar cotización ajena → `403 Forbidden` / `404 Not Found`.
  - **E2**: Cotización ya cerrada, expirada o convertida en venta → `409 Conflict`.
- **Postcondiciones**: Historial propio consultado o cotización abierta cancelada.

### `UC-CUS-07`: Recuperar contraseña por correo electrónico
- **Actor**: Visitante (usuario no autenticado), Customer, Employee, Administrator.
- **Objetivo**: Restablecer una contraseña olvidada mediante un token temporal enviado por correo electrónico sin revelar cuentas registradas.
- **Precondiciones**: Servicio SMTP disponible (Mailpit en desarrollo local; SMTP configurado en producción).
- **Flujo principal**:
  1. El usuario accede a "¿Olvidaste tu contraseña?" e ingresa su correo electrónico.
  2. El backend aplica *rate limiting*, genera un token seguro con expiración (ASP.NET Core Identity) si la cuenta existe y está activa, y envía el correo con el enlace de recuperación sin registrar el token en logs.
  3. El backend devuelve siempre una respuesta genérica exitosa sin confirmar si el correo existe.
  4. El usuario abre el enlace, ingresa la nueva contraseña y confirma.
  5. El backend valida el token y la política de contraseña, actualiza el hash, invalida el token usado y revoca todas las sesiones (`RefreshTokens`) activas del usuario.
- **Alternativas y excepciones**:
  - **E1**: Token inválido, ya usado o expirado → `400 Bad Request`.
  - **E2**: Exceso de solicitudes desde un mismo origen/correo → `429 Too Many Requests`.
- **Postcondiciones**: Contraseña restablecida, token invalidado y sesiones previas revocadas.

---

## 4. Casos de uso — Employee (según permisos granulares)

### `UC-EMP-01`: Gestionar clientes
- **Actor**: Employee (`Customers.View`, `Customers.Manage`), Administrator.
- **Objetivo**: Consultar directorio, ver historial comercial y registrar o actualizar clientes.
- **Precondiciones**: Actor autenticado con el permiso requerido.
- **Flujo principal**:
  1. El actor busca clientes en el directorio paginado y consulta su ficha (datos, cotizaciones y compras).
  2. Crea un cliente presencial o actualiza datos de contacto.
  3. El backend valida unicidad de correo y persiste cambios.
- **Alternativas y excepciones**:
  - **E1**: Sin permiso → `403 Forbidden`.
  - **E2**: Correo duplicado → `409 Conflict`.
- **Postcondiciones**: Registro de cliente actualizado sin borrado físico de historiales.

### `UC-EMP-02`: Administrar marcas y modelos
- **Actor**: Employee (`Inventory.Manage`), Administrator.
- **Objetivo**: Mantener catálogos normalizados de `Brand` y `VehicleModel`.
- **Precondiciones**: Permiso `Inventory.Manage` o rol `Administrator`.
- **Flujo principal**:
  1. El actor crea o edita marcas (`Brand`) y modelos (`VehicleModel`) asociados a una marca.
  2. El backend valida unicidad y persiste.
- **Alternativas y excepciones**:
  - **E1**: Nombre duplicado → `409 Conflict`.
  - **E2**: Intento de eliminar marca/modelo con unidades asociadas → `409 Conflict`.
- **Postcondiciones**: Catálogo maestro consistente para dar de alta unidades físicas.

### `UC-EMP-03`: Gestionar unidades físicas de inventario (y reserva manual)
- **Actor**: Employee (`Inventory.View`, `Inventory.Manage`), Administrator.
- **Objetivo**: Registrar, editar y cambiar manualmente el estado operativo de unidades físicas (`VehicleUnit`), incluyendo la publicación a `Available` (tras verificar ≥ 3 fotografías confirmadas) y la reserva manual (`Available → Reserved`).
- **Precondiciones**: Permiso correspondiente; `VehicleModel` existente.
- **Flujo principal**:
  1. El actor registra una nueva `VehicleUnit` en estado inicial `Inactive` con `VIN` único, kilometraje, precio en `CRC` (precisión decimal) y especificaciones.
  2. Para pasar de `Inactive` a `Available`, el backend verifica que existan al menos 3 fotografías válidas cargadas en Azure Blob Storage y confirmadas en SQL Server.
  3. Para reservar una unidad (`Available → Reserved`), el actor autorizado ejecuta el cambio de estado manualmente enviando `RowVersion`.
  4. El backend valida reglas, persiste el cambio y registra auditoría en `AuditLogs` dentro de la misma transacción.
- **Alternativas y excepciones**:
  - **E1**: `VIN` duplicado → `409 Conflict`.
  - **E2**: Intento de publicar como `Available` con menos de 3 fotografías confirmadas en BD → `409 Conflict`.
  - **E3**: Conflicto de `RowVersion` → `409 Conflict` solicitando recargar.
  - **E4**: Intento de modificar unidad `Sold` o fijar `Sold` manualmente → `409 Conflict`.
- **Postcondiciones**: Inventario actualizado con concurrencia protegida y trazabilidad en `AuditLogs`.

### `UC-EMP-04`: Administrar galería de fotografías
- **Actor**: Employee (`VehicleImages.Manage`), Administrator.
- **Objetivo**: Cargar, ordenar, elegir imagen principal y eliminar fotografías de una `VehicleUnit`.
- **Precondiciones**: Permiso `VehicleImages.Manage` o `Administrator`; unidad existente.
- **Flujo principal**:
  1. El actor sube una o varias fotografías (el vehículo admite al menos 3 fotografías).
  2. El backend valida tipo, firma binaria y tamaño, sube el archivo a Azure Blob Storage y guarda metadatos en SQL Server.
  3. El actor define imagen principal (`IsPrimary`), reordena o elimina fotografías.
- **Alternativas y excepciones**:
  - **E1**: Archivo inválido o excede tamaño → `400 Bad Request`.
  - **E2**: Error en SQL Server tras subir a Blob → compensación borrando el blob para evitar archivos huérfanos.
- **Postcondiciones**: Imágenes almacenadas en Blob Storage y metadatos sincronizados en SQL Server.

### `UC-EMP-05`: Atender y responder cotizaciones
- **Actor**: Employee (`Quotations.View`, `Quotations.Manage`), Administrator.
- **Objetivo**: Gestionar solicitudes de cotización desde revisión hasta respuesta comercial.
- **Precondiciones**: Permiso correspondiente; cotización existente.
- **Flujo principal**:
  1. El actor filtra la bandeja de cotizaciones pendientes y asigna una a su cargo (`InReview`).
  2. Registra precio ofertado, descuento, notas y vigencia (`ValidUntilUtc`), pasando a `Quoted`.
  3. Registra aprobación (`Approved`) o rechazo (`Rejected`) según respuesta comercial.
- **Alternativas y excepciones**:
  - **E1**: Vehículo vendido antes de responder → cotización bloqueada/cancelada (`409 Conflict`).
  - **E2**: Conflicto de `RowVersion` o transición inválida → `409 Conflict`.
- **Postcondiciones**: Cotización actualizada con trazabilidad de empleado responsable.

### `UC-EMP-06`: Registrar y consultar ventas
- **Actor**: Employee (`Sales.View`, `Sales.Create`), Administrator.
- **Objetivo**: Formalizar la venta de un vehículo de forma atómica y consultar comprobantes.
- **Precondiciones**: Permiso `Sales.Create` (para registrar); cliente existente; unidad en estado `Available` o `Reserved`.
- **Flujo principal**:
  1. El actor selecciona cliente, unidad (y cotización aprobada opcional), precio final, descuento y método de pago.
  2. El backend ejecuta transacción atómica mediante la estrategia de ejecución de EF Core: valida `RowVersion` y estado, crea `Sale` (`Completed`), cambia unidad a `Sold`, marca cotización origen como `ConvertedToSale`, cancela demás cotizaciones abiertas de esa unidad y registra auditoría.
- **Alternativas y excepciones**:
  - **E1**: Venta simultánea por otro empleado / conflicto `RowVersion` → `Rollback` y `409 Conflict`.
  - **E2**: Cotización expirada o vehículo ya vendido → `409 Conflict`.
- **Postcondiciones**: Venta registrada, vehículo marcado como `Sold` e inventario protegido.

---

## 5. Casos de uso — Administrator (exclusivos)

### `UC-ADM-01`: Gestionar empleados
- **Actor**: Administrator.
- **Objetivo**: Dar de alta, editar y desactivar/reactivar empleados del concesionario.
- **Precondiciones**: Actor autenticado con rol `Administrator`.
- **Flujo principal**:
  1. El administrador crea cuenta `Employee` + perfil laboral + permisos iniciales, o edita datos existentes.
  2. Al desactivar un empleado, el backend revoca inmediatamente todos sus Refresh Tokens y registra auditoría.
- **Alternativas y excepciones**:
  - **E1**: Actor no administrador → `403 Forbidden`.
  - **E2**: Correo o código de empleado duplicado → `409 Conflict`.
- **Postcondiciones**: Ciclo de vida laboral gestionado con seguridad y trazabilidad.

### `UC-ADM-02`: Administrar permisos granulares
- **Actor**: Administrator.
- **Objetivo**: Asignar o revocar los 9 permisos operativos a cada empleado.
- **Precondiciones**: Rol `Administrator`; empleado existente.
- **Flujo principal**:
  1. El administrador consulta el catálogo de 9 permisos y selecciona los permitidos para un empleado.
  2. El backend valida los códigos, actualiza *claims* en Identity y registra auditoría.
- **Alternativas y excepciones**:
  - **E1**: Intento de asignar permiso desconocido o exclusivo de administrador → `400 Bad Request`.
- **Postcondiciones**: Permisos aplicados por políticas de autorización en backend.

### `UC-ADM-03`: Gestionar administradores
- **Actor**: Administrator.
- **Objetivo**: Crear y administrar cuentas con rol `Administrator` sin riesgo de dejar el sistema sin administrador.
- **Precondiciones**: Rol `Administrator`.
- **Flujo principal**:
  1. El administrador lista cuentas `Administrator`, crea una nueva o cambia el estado de otra cuenta.
  2. El backend valida que permanezca al menos un administrador activo y que no sea autodesactivación.
- **Alternativas y excepciones**:
  - **E1**: Intento de desactivar al último administrador o a sí mismo → `409 Conflict`.
- **Postcondiciones**: Continuidad administrativa garantizada y auditada.

### `UC-ADM-04`: Anular venta registrada
- **Actor**: Administrator (exclusivo).
- **Objetivo**: Anular de manera controlada y auditada una venta `Completed`, sin eliminación física.
- **Precondiciones**: Rol `Administrator`; venta en estado `Completed`; motivo obligatorio.
- **Flujo principal**:
  1. El administrador ingresa el motivo obligatorio y el estado destino del inventario (`Available` o `Inactive`).
  2. En transacción atómica, el backend verifica que no haya sido anulada previamente, marca `Sale = Cancelled` con fecha UTC y administrador responsable, comprueba que no exista operación incompatible en inventario, actualiza la `VehicleUnit` y registra auditoría.
- **Alternativas y excepciones**:
  - **E1**: Actor es `Employee` → `403 Forbidden`.
  - **E2**: Venta ya anulada o motivo vacío → `409 Conflict` / `400 Bad Request`.
  - **E3**: Operación incompatible detectada sobre la unidad → `Rollback` y `409 Conflict`.
- **Postcondiciones**: Registro financiero original preservado, historial auditado e inventario restaurado de forma segura.

### `UC-ADM-05`: Consultar dashboard administrativo
- **Actor**: Administrator.
- **Objetivo**: Visualizar indicadores comerciales y gráficos interactivos del negocio.
- **Precondiciones**: Rol `Administrator`.
- **Flujo principal**:
  1. El administrador accede al dashboard y selecciona rango de fechas.
  2. El backend devuelve métricas agregadas (ventas e ingresos diarios/mensuales/anuales, cotizaciones pendientes, tasa de conversión, estado del inventario, vehículos más visitados y más vendidos).
  3. El frontend renderiza tarjetas KPI y gráficos con Recharts.
- **Alternativas y excepciones**:
  - **A1**: Sin actividad en el rango → muestra ceros y estados vacíos claros.
- **Postcondiciones**: Información ejecutiva consistente y separada por tipo de métrica.

### `UC-ADM-06`: Generar y exportar reportes comerciales
- **Actor**: Administrator.
- **Objetivo**: Consultar reportes detallados por período y exportarlos en CSV seguro.
- **Precondiciones**: Rol `Administrator`; rango de fechas válido.
- **Flujo principal**:
  1. El administrador elige reporte y filtros, visualiza resultados paginados y opcionalmente descarga el CSV.
  2. El backend sanitiza celdas contra inyección de fórmulas y formatea fechas en `America/Costa_Rica`.
- **Alternativas y excepciones**:
  - **E1**: Rango inválido o demasiado amplio → `400 Bad Request`.
- **Postcondiciones**: Reporte consultado o archivo CSV descargado.

### `UC-ADM-07`: Consultar historial de auditoría
- **Actor**: Administrator.
- **Objetivo**: Revisar la bitácora inmutable de operaciones críticas del sistema.
- **Precondiciones**: Rol `Administrator`.
- **Flujo principal**:
  1. El administrador filtra `AuditLogs` por fecha, actor, entidad o tipo de acción.
  2. El backend retorna registros paginados en modo solo lectura.
- **Alternativas y excepciones**:
  - **E1**: Usuario no administrador → `403 Forbidden`.
- **Postcondiciones**: Trazabilidad revisada sin posibilidad de alterar la bitácora.
