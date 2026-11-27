# Prueba Sande — Unificación de Productos Duplicados

Formulario Full-Stack para listar los códigos del **Proveedor 2** (p. ej. `D-OTERO D`), asignarles el código del **Proveedor 1** en la columna `CODIGO N` y unificarlos en una transacción: agrupación, cambio de prioridad y traspaso de stock.

- **Backend:** .NET 10 Web API + Microsoft.Data.SqlClient
- **Frontend:** Angular 22 con código moderno (standalone, signals, `httpResource`) + Angular Material
- **BD:** SQL Server público

---

## 1. Requisitos

| Herramienta | Versión | Uso |
|---|---|---|
| .NET SDK | 10 o superior (probado con SDK 11) | Compilar/ejecutar la API |
| Node.js + npm | Node 20+, npm 11 | Instalar y servir el frontend |
| Angular CLI | 22 (opcional, viene en `devDependencies`) | `ng build` |
| SQL Server | Acceso a `db82943.public.databaseasp.net,1433` |

---

## 2. Instalación y ejecución

### Backend

```bash
cd backend/SandeExam.Api
dotnet restore
dotnet run --urls "http://localhost:5123"
```

- OpenAPI: `http://localhost:5123/openapi/v1.json`
- La cadena de conexión está en `appsettings.json` (clave `ConnectionStrings:Default`).
- CORS permite `http://localhost:4200` y `https://localhost:4200` (`Cors:Origins`) ya que es la ruta por defecto de Angular.

> Si dotnet build falla con MSB3021, hay otra instancia de la API corriendo.

### Frontend

```bash
cd frontend
npm install
npm start
```

- Abrir `http://localhost:4200`.
- `npm start` usa la configuración `development`, que reemplaza `environment.ts` por `environment.development.ts`. Hoy `apiUrl` es `http://localhost:5123`, así que la API debe arrancar en ese mismo puerto.
- Los servicios (`core/services/*.ts`) y `httpResource` construyen URLs absolutas con `environment.apiUrl`.

### Base de datos

- La API consulta `dbo.tfc_vista_maestro_productos` y ejecuta el guardado con SQL parametrizado en `ProductoRepository.UnificarAsync` (dentro de la transacción, sin procedimientos almacenados).
- `scripts/sql/unificar.sql`: script transaccional manual con el caso `RC506-O → RC506` (más que nada para verificar sin la UI).
- `scripts/sql/verificacion.sql`: `SELECT` para comprobar stock, proveedores y tablas de agrupación.

---

## 3. Estructura del repositorio

```
.
├── backend/SandeExam.Api/
│   ├── Program.cs                         # DI, CORS, OpenAPI, MapControllers
│   ├── appsettings.json                   # ConnectionStrings:Default + Cors
│   ├── Controllers/
│   │   ├── ProveedoresController.cs       # GET /api/proveedores
│   │   ├── MarcasController.cs            # GET /api/marcas
│   │   └── ProductosController.cs         # GET consulta / GET principales / POST unificar
│   ├── Data/
│   │   ├── SqlConnectionFactory.cs        # crea SqlConnection desde IConfiguration
│   │   └── Repositories/
│   │       ├── ProveedorRepository.cs     # dbo.entidad
│   │       ├── MarcaRepository.cs         # dbo.marcas (+ join con la vista)
│   │       └── ProductoRepository.cs      # consulta, autocomplete y transacción
│   └── Models/
│       ├── Dtos/                          # respuestas de cada endpoint
│       ├── Requests/UnificarRequest.cs    # { unificaciones: [...] }
│       └── Responses/                     # { total, items } / { ok, procesadas }
├── frontend/
│   ├── src/environments/                  # apiUrl dev (5123) de / producción
│   └── src/app/
│       ├── app.ts / app.html              # estado global, búsqueda y guardado
│       ├── toolbar/                       # filtros superiores + botones 🔍/💾/Excel
│       ├── grid/                          # grilla, edición de CODIGO N, autocomplete
│       └── core/
│           ├── models/producto.models.ts  # interfaces TypeScript
│           └── services/                  # proveedor.service / marca.service / producto.service
└── scripts/sql/                           # unificar.sql + verificacion.sql
```

---

### Arquitectura general

```mermaid
flowchart TD
    A["toolbar.component.html<br/>Marca · Proveedor · #C · GPRS · ACDI"] --> B["toolbar.component.ts<br/>onBuscar() → BuscarEvent"]
    B --> C["app.ts<br/>onBuscar() → consultaReq (signal)"]
    C --> D["httpResource<br/>GET /api/productos/consulta"]
    D --> E["ProductosController.cs"]
    E --> F["ProductoRepository.cs<br/>BuildFilters + ConsultarAsync"]
    F --> G[("SQL Server<br/>tfc_vista_maestro_productos")]
    G --> H["app.ts<br/>effect → rows / total (signals)"]
    H --> I["grid.component.html<br/>MatTable + trackBy"]

    I --> J["grid.component.ts<br/>CODIGO N · autocomplete por fila"]
    J --> K["producto.service.ts<br/>GET /principales/buscar"]
    K --> E
    E --> L["ProductoRepository.cs<br/>BuscarPrincipalesAsync"]
    L --> G

    J --> M["app.ts<br/>onGuardar() resuelve códigos escritos"]
    M --> N["producto.service.ts<br/>POST /api/productos/unificar"]
    N --> E
    E --> O["ProductoRepository.cs<br/>UnificarAsync → BEGIN TRAN"]
    O --> P["SQL inline en la transacción (pasos 1-4 de la spec)"]
    P --> Q["4 tablas actualizadas"]
    Q --> R["COMMIT → consultaResource.reload()"]
    R --> I
```

### Lupa (consulta con filtros)

```mermaid
sequenceDiagram
    actor U as Usuario
    participant T as toolbar.component.ts
    participant A as app.ts
    participant HR as httpResource
    participant C as ProductosController.cs
    participant RP as ProductoRepository.cs
    participant DB as tfc_vista_maestro_productos

    U->>T: elige marca/proveedor, ajusta #C, GPRS, ACDI
    U->>T: clic en 🔍
    T->>A: buscar.emit(BuscarEvent)
    A->>HR: consultaReq.set(url + query params)
    HR->>C: GET /api/productos/consulta
    C->>RP: ConsultarAsync(idEntidad, marca, minClientes, tipos, situaciones)
    RP->>DB: SELECT COUNT(*) + SELECT filas (parámetros SQL)
    DB-->>A: { total, items }
    A->>A: effect → rows.set(items), total.set(total)
    A-->>U: tabla + "Total sobre CODIGO"
```

### Autocomplete de input `CODIGO N`

```mermaid
sequenceDiagram
    actor U as Usuario
    participant H as grid.component.html
    participant G as grid.component.ts
    participant S as producto.service.ts
    participant C as ProductosController.cs
    participant RP as ProductoRepository.cs

    U->>H: teclea en CODIGO N
    H->>G: onCodigoNInput(row, value)
    G->>G: rowChange → App actualiza signal (trackBy conserva el input)
    G->>G: debounce 350 ms por fila (groupBy + switchMap)
    G->>S: buscarPrincipales(value, idProducto, idEntidad)
    S->>C: GET /principales/buscar?q=&excluirId=&idEntidadOrigen=
    C->>RP: BuscarPrincipalesAsync
    RP->>RP: JOIN tfc_productos_rgb (id_prioridad=1)<br/>y NOT EXISTS códigos del proveedor 2
    RP-->>G: [{ idProducto, codigo, code, proveedor, producto }]
    U->>H: elige una opción o "Usar último"
    H->>G: onPrincipalSelected(row, codigo)
    G->>G: resuelve ProductoPrincipal → destId
    G->>G: rowChange → App guarda destId/principal
```

### Guardado masivo

```mermaid
sequenceDiagram
    actor U as Usuario
    participant T as toolbar.component.ts
    participant A as app.ts
    participant S as producto.service.ts
    participant C as ProductosController.cs
    participant RP as ProductoRepository.cs
    participant DB as SQL Server

    U->>T: clic en 💾
    T->>A: guardar.emit()
    A->>S: buscarPrincipales() para filas con texto pero sin destId
    S-->>A: destinos resueltos (exactos por codigo/code)
    A->>S: unificar({ unificaciones: [...] })
    S->>C: POST /api/productos/unificar
    C->>RP: UnificarAsync
    RP->>DB: BEGIN TRAN
    loop cada unificación
        RP->>DB: validar destino principal del proveedor 1
        RP->>DB: pasos 1-4 (SQL parametrizado en la transacción)
    end
    RP->>DB: COMMIT (o ROLLBACK ante cualquier error)
    DB-->>A: { ok: true, procesadas: N }
    A->>A: consultaResource.reload() → grilla actualizada
```

### Reglas aplicadas por `ProductoRepository` (spec §5.1)

```mermaid
flowchart TD
    A["id_producto_2 (origen) → id_producto_1 (destino)"] --> B{"¿origen = destino?"}
    B -- Sí --> X["Error → ROLLBACK"]
    B -- No --> C{"¿destino con id_prioridad = 1<br/>y del proveedor 1?"}
    C -- No --> X
    C -- Sí --> D["BEGIN TRAN"]
    D --> E["1. TFC_Productos_Agrupados_RGB<br/>insertar hijo (ocultar de la vista)"]
    E --> F["2. TFC_Productos_Agrupados_Finales_RGB<br/>upsert + reasignar madres previas"]
    F --> G["3. tfc_productos_rgb<br/>prioridad 2, codigo_prod_p del principal,<br/>id_producto_a/s = destino"]
    G --> H{"¿stock origen > 0?"}
    H -- Sí --> I["4. Sumar stock bodega por bodega al destino<br/>(crear fila si no existe) y dejar el origen en 0"]
    H -- No --> J["COMMIT"]
    I --> J
    J --> K["200 OK · procesadas = N"]
```

### Exportación a Excel

```mermaid
sequenceDiagram
    actor U as Usuario
    participant B as toolbar.component.html
    participant T as toolbar.component.ts
    participant A as app.ts
    participant X as xlsx (SheetJS)
    participant F as Navegador

    U->>B: clic en ⬇ (descargar tabla)
    B->>T: exportar.emit()
    T->>A: onExportar()
    A->>A: rows().map → SECCIÓN, CATEGORIA, CODIGO, CODE, PRODUCTO, #, TIPO, SITUACION, FUI, MARCA, CODIGO N
    A->>X: import('xlsx') + utils.json_to_sheet(data)
    X->>X: utils.book_new() + book_append_sheet(wb, hoja, "Unificacion")
    A->>X: XLSX.writeFile(wb, "unificacion.xlsx")
    X->>F: descarga del archivo
    F-->>U: Excel editable con la columna CODIGO N
```

### Importación desde Excel

```mermaid
sequenceDiagram
    actor U as Usuario
    participant B as toolbar.component.html
    participant T as toolbar.component.ts
    participant A as app.ts
    participant X as xlsx (SheetJS)
    participant S as producto.service.ts
    participant API as GET /principales/buscar

    U->>B: clic en ⬆ y elige .xlsx / .xls
    B->>T: onFileSelected(event) → importar.emit(file)
    T->>A: onImportar(file)
    A->>X: FileReader.readAsArrayBuffer + XLSX.read
    X-->>A: sheet_to_json → filas { CODIGO, CODIGO N }
    A->>A: map CODIGO → CODIGO N (solo celdas con valor)
    loop cada CODIGO N distinto
        A->>S: buscarPrincipales(code, undefined, idEntidad)
        S->>API: GET /principales/buscar?q=&idEntidadOrigen=
        API-->>A: opciones válidas
        A->>A: coincidencia exacta por codigo/code → resolved
    end
    A->>A: rows.update → si resuelve: codigoN + destId + principal. si no: solo codigoN
    A-->>U: mensaje "Importadas: X · Rellenadas: Y · Sin resolver: Z"
    Note over A: las filas sin resolver se validan en onGuardar() antes del POST /unificar
```

## 4. Algunas mejoras de experiencia
1. La barra superior de búsqueda se queda fija en la parte superior de la pantalla (sticky) para que al terminar de asignar códigos, no sea necesario hacer scroll hacia arriba para alcanzar el botón de guardar.
2. Cada vez que se selecciona un producto nuevo en CODIGO N, se guarda ese valor para crear una opción "Usar último", con eso es posible asignar varios productos al mismo código más cómodo y más rápido.
3. Al importar Excel, decidí no ejecutar de inmediato la transacción y opté por asignar los valores en los inputs, más que nada para permitir hacer un último chequeo visual, y correcciones en caso de.