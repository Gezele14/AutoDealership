# Diseño de Estadísticas, Dashboard y Reportes Comerciales — AutoDealership

## 1. Principios de analítica

1. **Separación estricta de métricas**: **Visitas** (`VehicleVisits`), **Cotizaciones** (`Quotations`) y **Ventas** (`Sales`) son eventos comerciales distintos con diferente significado y fuente de datos. Jamás se suman ni mezclan como una sola métrica.
2. **Solo ventas completadas en ingresos y moneda única `CRC`**: todos los importes financieros, precios de vehículos, cotizaciones, ventas e ingresos se expresan exclusivamente en **`CRC` (Colón costarricense)** utilizando precisión decimal exacta (`decimal` en C# / `DECIMAL(18,2)` en SQL Server; prohibido usar punto flotante). No se implementa conversión ni multimoneda en el MVP. Los indicadores de ventas e ingresos contabilizan **exclusivamente** registros de `Sales` con `Status = Completed`; las ventas `Cancelled` se excluyen de ingresos netos y pueden consultarse de forma separada en reportes de auditoría/anulaciones.
3. **Almacenamiento UTC y agrupación en `America/Costa_Rica`**: todas las fechas se almacenan en UTC en SQL Server, pero las agrupaciones **diarias, mensuales y anuales** del dashboard y reportes aplican el desplazamiento de zona horaria **`America/Costa_Rica` (UTC-6 sin cambio de horario de verano)** para que los cierres diarios/mensuales coincidan con el calendario comercial local.
4. **Rendimiento**: todas las consultas de analítica se ejecutan en modo solo lectura (`AsNoTracking`) y agregadas directamente en SQL Server.
5. **Acceso exclusivo**: todos los endpoints de dashboard y reportes están restringidos al rol **`Administrator`**.

---

## 2. Definición exacta de los 11 indicadores del Dashboard

| # | Indicador | Fuente de datos | Definición / Fórmula exacta | Tipo de visualización (Recharts / UI) |
|---|---|---|---|---|
| 1 | **Vehículos más visitados** | `VehicleVisits` + `VehicleUnits` + `VehicleModels` + `Brands` | Top `N` (por defecto 10) unidades o modelos ordenados descendentemente por `COUNT(VehicleVisits.Id)` dentro del rango de fechas seleccionado (visitas deduplicadas). | Gráfico de barras horizontal + tabla resumen |
| 2 | **Vehículos más vendidos** | `Sales` (`Status = Completed`) + `VehicleUnits` + `VehicleModels` + `Brands` | Top `N` marcas/modelos ordenados descendentemente por `COUNT(Sales.Id)` (unidades físicas vendidas) dentro del rango, acompañado del monto vendido acumulado. | Gráfico de barras horizontal |
| 3 | **Ventas diarias** | `Sales` (`Status = Completed`) | Conteo `COUNT(Sales.Id)` agrupado por fecha calendario en `America/Costa_Rica` (`SoldAtUtc` ajustado a UTC-6) dentro del rango solicitado (ej. últimos 30 días). | Gráfico de línea / barras |
| 4 | **Ventas mensuales** | `Sales` (`Status = Completed`) | Conteo `COUNT(Sales.Id)` agrupado por `(Año, Mes)` en `America/Costa_Rica` (ej. últimos 12 meses). | Gráfico de barras |
| 5 | **Ventas anuales** | `Sales` (`Status = Completed`) | Conteo `COUNT(Sales.Id)` agrupado por `Año` en `America/Costa_Rica`. | Gráfico de barras / comparativo anual |
| 6 | **Ingresos diarios (CRC)** | `Sales` (`Status = Completed`) | `SUM(Sales.FinalPrice)` en `CRC` (precisión decimal) agrupado por día calendario en `America/Costa_Rica`. | Gráfico de área / línea |
| 7 | **Ingresos mensuales (CRC)** | `Sales` (`Status = Completed`) | `SUM(Sales.FinalPrice)` en `CRC` (precisión decimal) agrupado por `(Año, Mes)` en `America/Costa_Rica`. | Gráfico de área / barras |
| 8 | **Ingresos anuales (CRC)** | `Sales` (`Status = Completed`) | `SUM(Sales.FinalPrice)` en `CRC` (precisión decimal) agrupado por `Año` en `America/Costa_Rica`. | Tarjeta KPI + gráfico comparativo anual |
| 9 | **Cotizaciones pendientes** | `Quotations` | Conteo en tiempo real de cotizaciones vigentes (`ValidUntilUtc >= UtcNow`) en estado `Pending` (con desglose opcional de `InReview` / `Quoted` aún abiertas y no expiradas). | Tarjeta KPI destacada |
| 10 | **Conversión de cotizaciones a ventas** | `Quotations` (y su vínculo con `Sales` `Completed`) | $\text{Tasa de conversión (\%)} = \frac{\text{Cotizaciones convertidas a venta válida en período}}{\text{Total de cotizaciones creadas en período}} \times 100$. Si el denominador es `0`, retorna `0%`. *(Se excluyen ventas anuladas posteriormente si se requiere precisión neta).* | Tarjeta KPI + embudo de estados |
| 11 | **Estado general del inventario** | `VehicleUnits` | Distribución actual de todas las unidades físicas agrupadas por `Status`: `Available`, `Reserved`, `Sold` e `Inactive` (`COUNT` y valor de lista agregado por estado). | Gráfico de dona/pastel + tarjetas de conteo |

---

## 3. Distinción del embudo comercial (Visitas ≠ Cotizaciones ≠ Ventas)

```mermaid
flowchart LR
    V["1. Visitas (VehicleVisits)<br/>Interés anónimo o autenticado<br/>(deduplicado por sesión)"]
    Q["2. Cotizaciones (Quotations)<br/>Intención formal de un Customer<br/>sobre unidad Available"]
    S["3. Ventas (Sales — Completed)<br/>Transacción cerrada que marca<br/>VehicleUnit = Sold"]

    V -->|"Tráfico hacia intención"| Q
    Q -->|"Tasa de conversión"| S
```

- Una **visita** nunca implica una cotización ni reserva inventario.
- Una **cotización** no descuenta inventario ni suma ingresos.
- Una **venta `Completed`** es la única métrica que suma ingresos reales y reduce inventario disponible.

---

## 4. Reportes comerciales y exportación CSV

### Reportes tabulares previstos (acceso exclusivo `Administrator`)
1. **Reporte de Ventas (CRC)**: rango de fechas obligatorio, filtros por marca, modelo, vendedor y estado (`Completed` / `Cancelled`); muestra folio, fecha (`America/Costa_Rica`), cliente, vendedor, vehículo (`VIN`), precio de lista (`CRC`), descuento (`CRC`), precio final (`CRC`) y método de pago.
2. **Reporte de Embudo de Cotizaciones**: conteo por estado (`Pending`, `InReview`, `Quoted`, `Approved`, `Rejected`, `ConvertedToSale`, `Expired`, `Cancelled`) y tiempo promedio de primera respuesta.
3. **Reporte de Inventario y Antigüedad**: listado de unidades con días transcurridos desde alta hasta hoy (o hasta fecha de venta), precio de lista y estado actual.
4. **Reporte de Tráfico vs. Conversión**: muestra por separado `Visitas`, `Cotizaciones` y `Ventas` por modelo/unidad para detectar vehículos con muchas visitas y baja conversión.

### Reglas de exportación CSV
- Codificación `UTF-8` con BOM para compatibilidad con Excel.
- **Protección contra *CSV Formula Injection***: cualquier valor textual que inicie con `=`, `+`, `-`, `@`, `\t` o `\r` se prefija con apóstrofe (`'`) antes de escapar comillas.
- Todas las fechas exportadas se presentan en **`America/Costa_Rica`**.
- Todo reporte exige rango de fechas acotado (por ejemplo máximo 1 año por descarga para proteger SQL Server).
