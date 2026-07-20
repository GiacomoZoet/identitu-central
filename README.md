# Identitu

Sistema de control de accesos para salas de juego. Consta de dos piezas:

- **`Identitu.Central`** — API REST en ASP.NET Core. Es la fuente única de verdad del
  directorio de clientes y del registro de accesos. Cada sala se autentica con una API
  key, obtiene un JWT y consulta o sincroniza contra esta API.
- **`Identitu.Dashboard`** — SPA en Vue 3 para el propietario (*owner*). Consume los
  endpoints de estadísticas para explorar entradas, visitantes y perfiles.

```
┌──────────────┐   API key → JWT    ┌──────────────────┐
│  Sala 1..N   │ ─────────────────► │                  │
│ (terminales) │   /api/clients     │ Identitu.Central │ ──► MySQL
└──────────────┘   /api/auth        │   (ASP.NET Core) │     (esquema
                                    │                  │      preexistente)
┌──────────────┐  login → JWT owner │                  │
│  Dashboard   │ ─────────────────► │                  │
│   (Vue 3)    │   /api/stats/*     └──────────────────┘
└──────────────┘
```

---

# Parte 1 — Backend (`Identitu.Central`)

## Stack

| Componente | Versión / Detalle |
|---|---|
| ASP.NET Core Web API | .NET 10 |
| Entity Framework Core | 9, con proveedor **Pomelo** para MySQL |
| Autenticación | JWT Bearer (HMAC-SHA256) |
| Hashing | BCrypt (API keys de sala y contraseñas de owner) |
| Base de datos | MySQL 8.x |

## Estructura del proyecto

```
Identitu.Central/
├── Controllers/     # Delgados: validan, llaman al servicio, devuelven resultado
│   ├── AuthController.cs      # Tokens de sala y de owner
│   ├── ClientsController.cs   # Directorio maestro de clientes
│   ├── StatsController.cs     # Estadísticas para el dashboard
│   └── DevController.cs       # Utilidades solo en Development
├── Services/        # Toda la lógica de negocio
│   ├── AuthService.cs         # Valida API key de sala → JWT
│   ├── OwnerAuthService.cs    # Login de owner → JWT con role=owner
│   ├── ClientService.cs       # CRUD y búsqueda de clientes, huellas
│   ├── StatsService.cs        # Consultas de entradas y visitantes
│   └── AccessService.cs       # Registro de accesos
├── Data/            # AppDbContext y la factory de design-time
├── Models/          # Entidades mapeadas a las tablas existentes
├── DTOs/            # Formas de petición y respuesta
└── Program.cs       # Composición: DI, CORS, autenticación, autorización
```

## Modelo de datos

> **Importante:** el esquema MySQL **ya existe** y **no lo gestiona EF Core**. Las
> entidades se mapean a las tablas mediante atributos `[Table]` y `[Column]`. **No
> ejecutes `dotnet ef database update`** contra una base de datos real: el snapshot de
> EF no coincide con el esquema y podría intentar recrear tablas.
>
> Los cambios de esquema se publican como SQL en el directorio `db/` y se aplican a mano.

Tablas principales:

| Tabla | Entidad | Descripción |
|---|---|---|
| `clients` | `Client` | Directorio maestro de clientes. `code` es el documento identificativo. Borrado lógico mediante la columna `deleted` (centinela `9999-12-31 23:59:59` = no borrado). |
| `controlstatics` | `ControlStatic` | Registro histórico de accesos y fuente de todas las estadísticas. `sala` indica el local (añadida por `db/2026-07-20-add-sala-to-controlstatics.sql`); `evento` guarda el **resultado** del acceso, no el local. |
| `users` | `SystemUser` | Usuarios del sistema. Un *owner* es una fila con `rol = 1` (configurable con `Owner:Rol`). |
| `fingers_sp` | `FingerSp` | Plantillas biométricas (huellas) asociadas a un `id_code`. |
| `salacredentials` | `SalaCredential` | Credenciales de las salas: `sala_id`, `api_key_hash` (BCrypt) y `activo`. Creada por `db/2026-07-20-add-salacredentials.sql`. |

## Autenticación

Existen **dos flujos de autenticación independientes**, ambos emiten un JWT firmado con
el mismo secreto y válido durante **8 horas**.

### 1. Salas (terminales)

Una sala envía su API key en claro y recibe un JWT con el claim `sala`.

```
POST /api/auth/token
{ "apiKey": "<clave-en-claro>", "salaId": "Sala1" }

→ 200 { "token": "eyJ..." }
→ 401 { "error": "INVALID_CREDENTIALS", "message": "Invalid sala ID or API key." }
```

La clave se compara con el hash BCrypt guardado en `salacredentials.api_key_hash`, y la
credencial debe estar activa (`activo = 1`). Ver *Cómo añadir una sala* más abajo.

### 2. Owner (dashboard)

```
POST /api/auth/owner/login
{ "login": "admin", "password": "<contraseña>" }

→ 200 { "token": "eyJ..." }
→ 401 { "error": "INVALID_CREDENTIALS", ... }
→ 409 { "error": "PASSWORD_NOT_SET", ... }   # primer acceso: usa set-password
```

El JWT de owner incluye los claims `role=owner`, `sub` (el login) y `name`. La política
de autorización `Owner` exige `role=owner` y protege todo `/api/stats/*`.

```
POST /api/auth/owner/set-password        # solo bootstrap del primer acceso
{ "login": "admin", "newPassword": "<contraseña>" }

→ 204 (sin contenido)
→ 409 { "error": "PASSWORD_ALREADY_SET", ... }
```

**Por qué existe `set-password`:** las contraseñas heredadas en la tabla `users` usan un
esquema antiguo no verificable. El servicio considera que una cuenta *no tiene contraseña
utilizable* mientras el valor almacenado no empiece por `$2a$`, `$2b$` o `$2y$` (es decir,
mientras no sea un hash BCrypt). En ese estado, y solo en ese estado, `set-password`
permite fijar una contraseña BCrypt sin autenticación previa. Una vez fijada, el endpoint
devuelve `409` y deja de poder usarse.

> ⚠️ **Consecuencia de seguridad:** cualquiera con acceso de red al servidor puede
> reclamar una cuenta de owner que todavía no tenga contraseña BCrypt. Fija la contraseña
> de todas las cuentas owner **antes** de exponer el servidor.

## Endpoints

Todos los endpoints excepto `/api/auth/*` requieren la cabecera:

```
Authorization: Bearer <token>
```

### Clients — requiere JWT de sala

Directorio maestro de clientes. Varios endpoints aceptan `?desde=` para *piggyback sync*:
además del recurso pedido, devuelven los cambios posteriores a esa fecha, ahorrando una
segunda llamada.

| Método | Ruta | Descripción |
|---|---|---|
| `GET` | `/api/clients/sync?desde=<ISO8601>` | Todos los clientes creados o modificados desde `desde`. |
| `GET` | `/api/clients?q=<texto>` | Busca por nombre, apellido o código. Cada término separado por espacios debe encontrar coincidencia. `q` vacío devuelve `[]`. |
| `GET` | `/api/clients/{code}` | Cliente por código. Admite `?desde=` para piggyback. |
| `POST` | `/api/clients/huella` | Cliente por plantilla de huella. |
| `POST` | `/api/clients` | Crea un cliente. |
| `PUT` | `/api/clients/{code}` | Actualiza un cliente (todos los campos opcionales). |
| `DELETE` | `/api/clients/{code}` | Borrado lógico. Admite `?desde=` para piggyback. |

**Buscar por huella:**

```
POST /api/clients/huella
{ "template": "<base64>", "desde": "2026-01-01T00:00:00" }

→ 200 <cliente>                                  # sin "desde"
→ 200 { "client": {...}, "changes": [...] }      # con "desde"
→ 400 { "error": "MISSING_TEMPLATE", ... }
→ 400 { "error": "INVALID_TEMPLATE", ... }       # base64 inválido
→ 404 { "error": "NOT_FOUND", ... }
```

**Crear un cliente:**

```
POST /api/clients
{
  "code": "00000000T",
  "documentType": "DNI/NIF",
  "name": "JOSE",
  "lastName": "FERNANDEZ",
  "dateOfBirth": "1986-03-16",
  "sex": "M",
  "nationality": "ES",
  "email": "jose@example.com",
  "phone": "600000000"
}

→ 201 <cliente>
→ 409 { "error": "DUPLICATE_CODE", ... }
→ 400 { "error": "INVALID_VALUE", ... }
```

Los campos `sex` (`M` | `F` | `X`, vacío si se desconoce, convención MRZ de OACI) y
`nationality` (ISO 3166-1 alpha-2, p. ej. `ES`, `RO`, `MA`) son opcionales.

### Stats — requiere JWT de owner (`role=owner`)

| Método | Ruta | Descripción |
|---|---|---|
| `GET` | `/api/stats/entries` | Entradas paginadas dentro de un rango de fechas. |
| `GET` | `/api/stats/visitors` | Visitantes agregados con su recuento de entradas. |
| `GET` | `/api/stats/salas` | Lista de salas conocidas. |
| `GET` | `/api/stats/visitors/{code}` | Perfil completo de un visitante. |
| `GET` | `/api/stats/visitors/{code}/entries` | Historial completo de entradas de un visitante. |
| `GET` | `/api/stats/overview` | Agregados para los gráficos del dashboard. |
| `GET` | `/api/stats/visitors/{code}/activity` | Actividad de un visitante para sus gráficos. |
| `GET` | `/api/stats/nationalities` | Códigos de nacionalidad en uso, para el desplegable. |

```
GET /api/stats/entries?from=<ISO>&to=<ISO>&sala=<id>&page=1&pageSize=50
→ {
    "total": 120, "page": 1, "pageSize": 50,
    "items": [ { "id", "fecha", "code", "name", "surname",
                 "sala", "tipoDocumento", "tipo" } ]
  }

GET /api/stats/visitors?from=<ISO>&to=<ISO>&sala=<id>&q=<texto>
→ [ { "code", "name", "surname", "entryCount", "firstSeen", "lastSeen" } ]

GET /api/stats/salas
→ [ "Sala1", "Sala2" ]

GET /api/stats/visitors/{code}
→ { "code", "name", "surname", "documentType", "dateOfBirth", "email", "phone",
    "totalEntries", "firstSeen", "lastSeen", "bySala": [ { "sala", "count" } ] }
→ 404 { "error": "NOT_FOUND", ... }

GET /api/stats/visitors/{code}/entries?page=1&pageSize=50
→ { "total", "page", "pageSize", "items": [ ... ] }   # más recientes primero

GET /api/stats/overview?months=12&sala=<id>
→ {
    "months":      [ "2025-08", …, "2026-07" ],          // etiquetas, más antigua primero
    "totals":      [ 1820, … ],                          // total por mes, alineado a months
    "series":      [ { "sala", "counts": [ … ] } ],       // por sala y mes, alineado a months
    "salaTotals":  [ { "sala", "count" } ],               // totales de la ventana, mayor primero
    "topVisitors": [ { "code", "name", "surname", "count" } ]   // 10 más frecuentes
  }

GET /api/stats/visitors/{code}/activity?months=12
→ {
    "months":        [ "2025-08", …, "2026-07" ],
    "monthlyCounts": [ 61, … ],                          // visitas por mes, alineado a months
    "heatmap":       [ { "day", "hour", "count" } ]       // day 0=domingo…6=sábado, hour 0..23
  }
```

Reglas de validación y paginación:

- `from` y `to` son obligatorios en `/entries` y `/visitors` → `400 MISSING_RANGE`.
- Si `to` < `from` → `400 INVALID_RANGE`.
- `pageSize` se limita a **200**; `page` y `pageSize` menores que 1 se ajustan a 1.
- En `/api/stats/visitors`, si se envía `q` la búsqueda **ignora el rango de fechas**:
  un visitante debe encontrarse aunque su última visita quede fuera del rango. El rango
  solo acota el listado por defecto, sin búsqueda.
- Los endpoints de gráficos (`/overview` y `/activity`) **no usan `from`/`to`**. Trabajan
  sobre una ventana fija de los últimos `months` meses naturales, terminando en el mes
  actual; `months` se limita a 1–60 (por defecto 12). En `/overview` el filtro `sala` sí
  se aplica. Es deliberado: una comparación mes a mes necesita una ventana estable,
  independiente del selector de fechas de las tablas.
- `heatmap` solo devuelve las celdas con actividad; una rejilla completa serían 168
  celdas casi vacías por respuesta.
- `sex` (`M`|`F`|`X`) y `nationality` (ISO alpha-2) filtran `/entries`, `/visitors` y
  `/overview`. Se normalizan a mayúsculas, así que `?sex=m&nationality=es` vale. Un valor
  inválido devuelve `400 INVALID_FILTER`; uno vacío se trata como «sin filtro».
- **Filtrar por sexo o nacionalidad excluye a quien no tenga ficha de cliente.** Ambos
  atributos viven en `clients`, no en el registro de accesos, así que quien solo ha sido
  escaneado desaparece de los resultados filtrados. Sin filtros sí aparece.
- `/api/stats/visitors/{code}` toma la actividad de `controlstatics` y enriquece los datos
  personales desde `clients`. Si no hay ninguna entrada para ese código, devuelve `404`
  aunque el cliente exista en el directorio.

### Formato de errores

Todos los errores comparten la misma forma:

```json
{ "error": "CODIGO_ERROR", "message": "Descripción legible" }
```

---

## Puesta en marcha del servidor

### Requisitos previos

- **.NET 10 SDK**
- **MySQL 8.x** en ejecución
- Cliente `mysql` para importar el esquema

### Paso 1 — Crear la base de datos e importar el esquema

El esquema es preexistente y se distribuye como volcado SQL, `id_access_control.sql`, en la
raíz del proyecto.

> ⚠️ **El volcado NO está en el repositorio y no debe estarlo.** Contiene datos personales
> reales (nombres, DNI, fechas de nacimiento, emails, teléfonos), así que está en
> `.gitignore`. Consíguelo por un canal privado y déjalo en la raíz del proyecto; nunca lo
> subas a git, ya que quedaría en el historial de forma permanente aunque se borre después.
>
> Los scripts de `db/` sí están versionados: son solo cambios de esquema, sin datos.

```bash
mysql -u root -p -e "CREATE DATABASE id_access_control CHARACTER SET utf8mb4;"
mysql -u root -p id_access_control < id_access_control.sql
```

Aplica después las migraciones manuales de `db/` en orden cronológico:

```bash
mysql -u root -p id_access_control < db/2026-07-20-add-sex-nationality.sql
mysql -u root -p id_access_control < db/2026-07-20-add-salacredentials.sql
mysql -u root -p id_access_control < db/2026-07-20-add-sala-to-controlstatics.sql
```

> Recuerda: **no uses `dotnet ef database update`**. El esquema no lo gestiona EF.

### Paso 2 — Generar el secreto JWT

Debe tener **como mínimo 32 caracteres**. El servidor comprueba esta condición al
arrancar y **falla inmediatamente** si no se cumple.

```bash
openssl rand -base64 48
```

Guarda el resultado: es la variable `Jwt__Secret`.

> El mismo secreto firma y valida los tokens de sala y de owner. Si lo cambias, todos los
> tokens en circulación dejan de ser válidos.

### Paso 3 — Dar de alta las salas

Ver la sección **Cómo añadir una sala**, más abajo. Si de momento solo vas a usar el
dashboard, puedes omitir este paso: el dashboard únicamente necesita el flujo de owner del
paso 4.

### Paso 4 — Fijar la contraseña del owner

Localiza (o crea) la fila de owner en `users`, con `rol = 1`:

```sql
SELECT id, login, rol FROM users WHERE rol = 1;
```

Con el servidor levantado, fija su contraseña **una sola vez**:

```bash
curl -X POST http://localhost:5139/api/auth/owner/set-password \
  -H "Content-Type: application/json" \
  -d '{ "login": "admin", "newPassword": "<contraseña-fuerte>" }'
→ 204
```

Hazlo antes de exponer el servidor a la red (ver el aviso de seguridad más arriba).

### Paso 5 — Configurar las variables de entorno

| Variable | Obligatoria | Descripción |
|---|---|---|
| `Jwt__Secret` | Sí | Clave de firma HMAC-SHA256. Mínimo 32 caracteres. |
| `ConnectionStrings__Default` | Sí | Cadena de conexión MySQL. |
| `Jwt__Issuer` | No | Emisor. Por defecto `IdentituServer` (en `appsettings.json`). |
| `Jwt__Audience` | No | Audiencia. Por defecto `IdentituSalas`. |
| `Owner__Rol` | No | Valor de `users.rol` que identifica a un owner. Por defecto `1`. |
| `ASPNETCORE_ENVIRONMENT` | No | `Development` o `Production`. |

El doble guion bajo (`__`) es el separador de secciones de configuración en .NET; equivale
a `Jwt:Secret` en `appsettings.json`.

> `appsettings.json` incluye `Jwt.Secret` y `ConnectionStrings.Default` **vacíos** a
> propósito: son marcadores de posición. No pongas secretos reales ahí, ya que el archivo
> está bajo control de versiones. Usa variables de entorno o `dotnet user-secrets`.

### Paso 6 — Arrancar

```bash
Jwt__Secret="<tu-secreto-de-32-o-mas-caracteres>" \
ConnectionStrings__Default="Server=localhost;Database=id_access_control;User=root;Password=<pass>;" \
dotnet run --project Identitu.Central
```

El servidor escucha en `http://localhost:5139` (y `https://localhost:7032` con el perfil
`https`).

### CORS

`Program.cs` define la política `Dashboard`, que permite **únicamente**
`http://localhost:5173` (el servidor de desarrollo de Vite). Para desplegar el dashboard
en otro origen, añade ese origen a la política.

---

## Cómo añadir una sala

Cada sala (terminal) se autentica con una **API key**. El servidor guarda únicamente su
**hash BCrypt**: la clave en claro se genera una vez, se entrega a la sala y no se vuelve a
poder recuperar desde el servidor. Si se pierde, se genera una nueva.

Requisito previo: haber aplicado `db/2026-07-20-add-salacredentials.sql` (paso 1 de la
puesta en marcha).

### 1. Elige el `sala_id`

Un código corto y estable que identifique el local: `SALA1`, `ALICANTE`, `ELCHE`.

> **No lo cambies después.** El `sala_id` viaja como claim `sala` en el JWT de la sala y es
> la identidad del terminal. Trátalo como un identificador interno, no como un nombre para
> mostrar: si algún día quieres reetiquetar el local de cara al usuario, cambia el nombre
> visible, no el `sala_id`.

### 2. Genera la API key en claro

```bash
openssl rand -hex 32
```

Guárdala en el gestor de contraseñas **antes de continuar**. Es el único momento en que
existe en claro.

### 3. Calcula su hash BCrypt

Con el servidor levantado en Development:

```bash
curl "http://localhost:5139/api/dev/hash?value=<clave-en-claro>"
→ { "hash": "$2a$11$..." }
```

`GET /api/dev/hash` devuelve **404 fuera de Development**, por lo que no queda expuesto en
producción. Para dar de alta una sala contra un servidor de producción, calcula el hash en
tu entorno local (o con cualquier utilidad BCrypt) y lleva solo el hash al servidor.

### 4. Inserta la credencial

```sql
INSERT INTO `salacredentials` (`sala_id`, `api_key_hash`, `activo`)
VALUES ('SALA1', '$2a$11$...', 1);
```

No hace falta reiniciar el servidor: la credencial se consulta en cada petición de token.

### 5. Comprueba que funciona

```bash
curl -X POST http://localhost:5139/api/auth/token \
  -H "Content-Type: application/json" \
  -d '{ "apiKey": "<clave-en-claro>", "salaId": "SALA1" }'
→ 200 { "token": "eyJ..." }
```

Un `401 INVALID_CREDENTIALS` significa que el `sala_id` no existe, que la clave no coincide
con el hash, o que la credencial está desactivada.

Entrega a la sala su `sala_id` y su clave **en claro**. El token dura 8 horas, así que el
terminal debe renovarlo periódicamente.

### Revocar o rotar una credencial

Para desactivar un terminal (robado, sustituido, dado de baja):

```sql
UPDATE `salacredentials` SET `activo` = 0 WHERE `sala_id` = 'SALA1';
```

Surte efecto de inmediato para los tokens nuevos, **pero los JWT ya emitidos siguen siendo
válidos hasta que caduquen** (máximo 8 horas): `activo` se comprueba al emitir el token, no
al validarlo. Si necesitas un corte inmediato, rota también `Jwt__Secret`, teniendo en
cuenta que eso invalida las sesiones de **todas** las salas y de los owners.

Para rotar la clave de una sala, repite los pasos 2–3 y actualiza el hash:

```sql
UPDATE `salacredentials` SET `api_key_hash` = '$2a$11$...' WHERE `sala_id` = 'SALA1';
```

### Listar las salas dadas de alta

```sql
SELECT `sala_id`, `activo` FROM `salacredentials` ORDER BY `sala_id`;
```

---

# Parte 2 — Frontend (`Identitu.Dashboard`)

## Stack

| Componente | Versión |
|---|---|
| Vue | 3.5 (`<script setup>`, Composition API) |
| TypeScript | 6.0 |
| Vite | 8 |
| Pinia | 3 (estado) |
| Vue Router | 4 |
| Chart.js + vue-chartjs | 4.5 / 5.3 (gráficos) |
| chartjs-chart-matrix | 3.0 (mapa de calor semana/hora) |
| Vitest + Vue Test Utils | Tests unitarios sobre jsdom |

No hay librería de componentes ni framework de CSS: los estilos son propios. Los gráficos
sí usan Chart.js a través de `vue-chartjs`.

## Estructura

```
Identitu.Dashboard/src/
├── api/client.ts            # Wrapper de fetch: añade el Bearer, gestiona el 401
├── components/
│   ├── AppHeader.vue
│   ├── DateRangePicker.vue
│   ├── EntriesTable.vue
│   ├── VisitorsTable.vue
│   └── charts/              # Gráficos Chart.js + su lógica de datos y tema
│       ├── MonthlyTrendChart.vue
│       ├── MonthlyBySalaChart.vue
│       ├── SalaBreakdownChart.vue
│       ├── TopVisitorsChart.vue
│       ├── WeekHourHeatmap.vue
│       ├── chartData.ts     # Construcción de datasets de Chart.js (pura, testeable)
│       └── chartTheme.ts    # Paleta y tokens, sensible al tema claro/oscuro
├── composables/useTheme.ts  # Alternancia y persistencia de tema claro/oscuro
├── stores/
│   ├── auth.ts              # Token de owner, login, set-password, logout
│   └── dashboardFilters.ts  # Filtros del dashboard, persistentes entre rutas
├── views/
│   ├── LoginView.vue
│   ├── DashboardView.vue
│   └── VisitorProfileView.vue
├── router/index.ts
└── main.ts
```

## Gráficos

`DashboardView` muestra cuatro gráficos alimentados por una sola llamada a
`/api/stats/overview`: evolución mensual, entradas por sala y mes, reparto por sala
(donut) y visitantes más frecuentes. `VisitorProfileView` muestra dos, desde
`/api/stats/visitors/{code}/activity`: visitas por mes y un mapa de calor de día de la
semana × hora.

Los gráficos usan la **ventana fija de 12 meses** descrita en la sección de endpoints, no
el selector de fechas de las tablas. Conviene saberlo: si el rango de las tablas queda
fuera de los datos, las tablas salen vacías mientras los gráficos siguen llenos. No es un
fallo, son dos ventanas temporales distintas.

`chartTheme.ts` lee los tokens CSS del sistema de diseño con `getComputedStyle`, así que
los gráficos se reconstruyen al cambiar entre tema claro y oscuro. `chartData.ts`
concentra la transformación de datos en funciones puras, testeables sin montar
componentes.

Si una respuesta viene vacía o malformada, las vistas caen a la forma vacía en lugar de
propagar `null`: los componentes indexan esos arrays y un `null` reventaría el render de
toda la página, no solo del gráfico.

## Rutas

| Ruta | Vista | Protegida |
|---|---|---|
| `/login` | `LoginView` | No |
| `/` | `DashboardView` | Sí |
| `/visitors/:code` | `VisitorProfileView` | Sí |

El guard `router.beforeEach` redirige a `/login` cuando falta el token, y de `/login` al
dashboard cuando ya existe.

## Autenticación en el cliente

El token de owner se guarda en `localStorage` bajo la clave `owner_token`.

- `src/api/client.ts` envuelve `fetch`: añade `Authorization: Bearer <token>` y, ante una
  respuesta **401**, borra el token y redirige a `/login`. Así una sesión caducada
  (los JWT duran 8 horas) expulsa al usuario en lugar de dejar la interfaz en un estado
  roto.
- El store `auth` gestiona `login`, `setPassword` y `logout`. `login` devuelve
  `'ok' | 'needs-password' | 'invalid'`, de forma que la vista de login puede mostrar el
  formulario de primera contraseña al recibir un `409` del backend.

## Estado de los filtros

`stores/dashboardFilters.ts` mantiene rango de fechas, sala, búsqueda y página en un store
de Pinia en lugar de en el estado local del componente. Motivo: `DashboardView` se
desmonta al navegar a un perfil de visitante y se vuelve a montar al regresar; el store
sobrevive a ese ciclo y conserva la selección del usuario. Por defecto el rango son los
**últimos 30 días**.

## Puesta en marcha del frontend

### Requisitos previos

- **Node.js 20+** y npm
- El backend en marcha en `http://localhost:5139`

### Instalar y arrancar

```bash
cd Identitu.Dashboard
npm install
npm run dev
```

El dashboard queda en `http://localhost:5173`.

### Proxy de desarrollo

`vite.config.ts` redirige `/api` a `http://localhost:5139`. Por eso el código del cliente
usa rutas relativas (`/api/stats/entries`) y no hay que configurar ninguna URL base. Si el
backend escucha en otro puerto, ajusta el `target` del proxy.

### Compilar para producción

```bash
npm run build     # vue-tsc -b && vite build → dist/
npm run preview   # sirve dist/ localmente
```

El build hace comprobación de tipos: **un error de TypeScript rompe la compilación**.
(Hoy falla por la funcionalidad a medio implementar; ver *Estado actual*.) En
producción no existe el proxy de Vite, así que sirve `dist/` detrás del mismo origen que
la API, o añade el origen del dashboard a la política CORS `Dashboard`.

---

# Tests

### Backend

```bash
dotnet test
```

Pruebas unitarias con xUnit sobre EF Core InMemory, en `Identitu.Central.Tests/`.

### Frontend

```bash
cd Identitu.Dashboard
npm test          # vitest run
```

---

# Estado actual

## Lo que funciona hoy

El camino **owner → dashboard** está operativo de extremo a extremo: login de owner,
`/api/stats/*` y las tres vistas del dashboard. Se apoya solo en tablas que existen
(`users`, `controlstatics`, `clients`).

La autenticación de salas (`POST /api/auth/token` → `/api/clients/*`) ya tiene esquema:
`db/2026-07-20-add-salacredentials.sql`. Ver *Cómo añadir una sala*.

**Toda la suite de tests pasa**: 77 en el backend (`dotnet test`) y 50 en el frontend
(`npm test`), y `npm run build` compila sin errores.

## Datos históricos sin sala

`controlstatics` no tenía columna de sala: `StatsService` leía `evento`, que en realidad
guarda el **resultado** del acceso (`'ACCESO PERMITIDO - usuario NO registrado'`), de modo
que el desplegable «Sala» del dashboard listaba resultados en vez de locales. Ya está
corregido: `db/2026-07-20-add-sala-to-controlstatics.sql` añade la columna `sala` y el
código usa `sala` y `evento` cada uno para lo suyo.

Queda una consecuencia: **las filas anteriores a la columna tienen `sala` en blanco.** No
hay forma de saber a qué local pertenecen, así que:

- `/api/stats/salas` las omite (filtra los valores vacíos), para que el desplegable no
  muestre una opción vacía.
- No coinciden con ningún filtro de sala, así que filtrar por sala oculta todo el
  histórico.

Si todos los datos existentes son de un único local, descomenta el `UPDATE` que hay al
final del script para atribuirlos.

## Ruta de escritura de las salas sin exponer

`AccessService` está registrado en el contenedor de dependencias y escribe en
`controlstatics` con piggyback de cambios, pero **ningún controlador lo usa**: no existe un
`AccessController`, así que las salas todavía no pueden registrar accesos vía API.

Además, solo registra el acceso **cuando el cliente existe**. Los accesos de usuarios no
registrados —que sí aparecen en los datos de producción, con `evento` = `'ACCESO PERMITIDO
- usuario NO registrado'`— no se guardarían. Corregirlo requiere decidir qué escribir en
las columnas que hoy se toman del cliente (`name`, `surname`, `fecha_nacimiento`, esta
última `NOT NULL`), ya que `AccessRequest` no las trae. Queda pendiente.

## `DbSet` heredados sin tabla

`AppDbContext` declara `Personas`, `Entradas` y `Cambios`, que no tienen tabla en el
esquema. Solo los usan los controladores heredados descritos más abajo.

## Sin datos de sexo

El filtrado por sexo y nacionalidad está implementado, pero **la columna `sex` está vacía
para todos los clientes**, así que filtrar por sexo devuelve siempre cero resultados. No es
un fallo del filtro: no hay dato que filtrar.

La migración `db/2026-07-20-add-sex-nationality.sql` rellenó `nationality = 'ES'` para los
titulares de DNI/NIF, pero el sexo no se puede deducir del tipo de documento y se dejó en
blanco a propósito, en vez de adivinarlo.

El dato existe en otro sitio: `controlstatics.mrz_string` guarda la MRZ leída del
documento, y en el formato TD1 de OACI el carácter de sexo va en la segunda línea, justo
detrás de la fecha de nacimiento y su dígito de control (`7503186M2911054ESP…` → `M`). Se
podría rellenar `clients.sex` a partir de ahí para las personas con MRZ registrada. Queda
pendiente: no está hecho.

Mientras tanto, el desplegable de sexo funciona pero no devolverá nada.

## Controladores heredados

Existen además dos controladores heredados, `PersonasController` y `EntradasController`,
que dependen de `PersonaService` y `EntradaService`. Estos servicios **no están
registrados en el contenedor de dependencias** de `Program.cs`, por lo que esos endpoints
fallan en tiempo de ejecución. Los reemplazan `ClientsController` y el registro en
`controlstatics`, y por eso no se documentan aquí.

# Documentación adicional

| Documento | Contenido |
|---|---|
| `docs/overview.es.html` | Resumen de la aplicación |
| `docs/api-tests.es.html` | Referencia de tests de API |
| `docs/design/` | Especificaciones y planes de diseño |
| `.postman/` | Colección de Postman |
