# Arquitectura del backend

Cómo está organizado el código y por qué. Las reglas que debe cumplir están en [`AGENTS.md`](../AGENTS.md); lo que ocurre en cada
petición, en [`flujos.md`](flujos.md); el detalle de cada módulo, en [`modulos.md`](modulos.md).

## Vista general

Es un monolito modular: una sola API, un solo proyecto y una sola base, divididos en módulos por dominio. Cada módulo separa sus
reglas de HTTP y de la base de datos.

```mermaid
flowchart LR
  F[Frontend] -->|HTTPS| P[Proxy]
  P -->|HTTP, puerto 8080| A[API de C#]
  A -->|Conexión cifrada| B[(SQL Server)]
  M["Comando migrar<br/>(misma imagen)"] -->|Cambia el esquema| B
```

En desarrollo no hay proxy: `compose.yaml` publica la API en `localhost:8080`. Producción está en [`despliegue.md`](despliegue.md).

**Tecnologías:** .NET 10 · ASP.NET Core Minimal APIs · EF Core 10 con SQL Server · OpenAPI y Swagger UI · xUnit · Docker.

## Carpetas

```
src/Certus.Api/
  Program.cs    arranque: configuración, servicios, middleware y rutas
  Comandos/     migrar, crear-primer-rh y sembrar-prueba
  Core/         configuración, errores, CORS, proxies, log de peticiones, salud y Swagger
  Shared/       DbContext, repositorio base, transacciones, bloqueos, lectura de entradas y migraciones
  Modules/<Módulo>/
    Domain/          entidades, reglas, excepciones e interfaces de repositorio
    Application/     casos de uso, DTOs y puertos hacia otros módulos
    Infrastructure/  configuración de EF, repositorios y adaptadores
    Presentation/    endpoints, lectura de la petición y registro de servicios
tests/Certus.Tests/
  Contrato/     pruebas HTTP contra la API en marcha
  Modulos/      reglas y casos de uso, sin base de datos
  *.cs          arquitectura, base de la API y comandos
```

Cada módulo tiene solo las carpetas que necesita.

## Capas

Las dependencias apuntan hacia el dominio:

```mermaid
flowchart LR
  P[Presentation] --> A[Application] --> D[Domain]
  P --> D
  I[Infrastructure] -->|implementa sus interfaces| A
  I --> D
  P -.->|solo para registrar servicios| I
```

| Capa | Contiene | No puede usar |
|---|---|---|
| `Domain` | Entidades, reglas e interfaces de repositorio | ASP.NET Core, EF Core, otras capas ni otros módulos |
| `Application` | Casos de uso y puertos | ASP.NET Core, EF Core ni otros módulos |
| `Infrastructure` | EF, consultas y adaptadores hacia otros módulos | — |
| `Presentation` | HTTP: leer la petición, llamar al caso de uso, auditar y responder | Reglas de negocio |

`ArquitecturaTests` comprueba las dos primeras filas. Las otras dos se revisan a mano.

## Dependencias entre módulos

`Domain` y `Application` no conocen a otros módulos. Si un caso de uso necesita algo de otro, declara un **puerto** en su `Application`
y un adaptador de su `Infrastructure` lo resuelve:

| Módulo | Puerto | Qué obtiene | De |
|---|---|---|---|
| `auth` | `IEmpleadosParaAcceso` | Correo y si está activo | `empleados` |
| `calendario` | `IColaboradores` | Cumpleaños de los activos | `empleados` |
| `empleados` | `IAlcances` | A quién ve y modifica el usuario | `roles` |
| `empleados`, `usuarios` | `IProteccionDeRh` (uno cada uno) | Que quede otra persona de RH con acceso | `roles` |
| `organizacion` | `IDirectorioEmpleados` | Si el empleado existe | `empleados` |
| `roles` | `IOrganigrama` | Departamentos a cargo y los que responden a ellos | `organizacion` |
| `roles` | `IPersonasDeRh` | Personas de RH que pueden entrar | `auth` |
| `vacaciones` | `IPlantilla` | Empleados, encargados y si hay Gerencia General | `empleados`, `organizacion`, `roles` |
| `vacaciones` | `IDescansos` | Descansos oficiales | `calendario` |
| `vacaciones` | `IHorariosDePersonas` | Qué días trabaja una persona | `horarios` |
| `vacaciones` | `IUsuarios` | Rol, alcance y permisos del usuario | `roles` |
| `horarios` | `IAusencias` | Vacaciones y permisos aprobados | `vacaciones` |
| `horarios` | `IPersonal` | Personas y alcance del usuario | `empleados`, `roles` |
| `horarios` | `IDescansosOficiales` | Descansos oficiales | `vacaciones`, que los toma de `calendario` |

Además:

- `Presentation` usa de otros módulos solo tres piezas: `RequierePermiso` (`roles`), `Auditar` (`auditoria`) e `IdUsuario()`
  (`auth`).
- `Infrastructure` puede consultar tablas de otro módulo y declarar llaves foráneas hacia ellas, porque la base es una.
- Hay dependencias circulares entre módulos, como `empleados` ↔ `organizacion`. Por eso es un solo proyecto: .NET no las permite entre
  proyectos.

## Datos

Relaciones principales. Las columnas de cada tabla están en la carpeta `Infrastructure` de su módulo.

```mermaid
erDiagram
  empleados |o--o| usuarios : "tiene cuenta"
  usuarios ||--o{ sesiones : abre
  empleados ||--o| roles_empleados : tiene
  roles_catalogo ||--o{ roles_empleados : "se asigna"
  roles_catalogo ||--o{ permisos_rol : "historial de permisos"
  departamentos |o--o{ empleados : agrupa
  puestos |o--o{ empleados : ocupa
  oficinas |o--o{ empleados : ubica
  perfiles |o--o{ empleados : describe
  departamentos ||--o{ detalle_departamentos_jefes : "a cargo de"
  empleados |o--o{ detalle_departamentos_jefes : dirige
  empleados ||--o{ solicitudes_vacaciones : pide
  solicitudes_vacaciones ||--o{ aprobaciones_vacaciones : pasos
  empleados ||--o{ movimientos_vacaciones : saldo
  solicitudes_vacaciones |o--o{ movimientos_vacaciones : origina
  motivos_permiso |o--o{ solicitudes_vacaciones : "si es permiso"
  motivos_permiso ||--o{ topes_permiso : limita
  horarios ||--o{ horario_dias : "días y horas"
  horarios ||--o{ asignaciones_horario : "se asigna"
  empleados ||--o{ asignaciones_horario : tiene
  empleados ||--o{ cambios_horario : "cambio de un día"
```

Sin relaciones: `auditoria`, para que el rastro sobreviva a quien se borra, e `intentos_login`, que cuenta también correos sin cuenta.
El diagrama omite `id_borrado_por`, que apunta a `empleados`.

El esquema solo lo cambia una migración de EF. La API no migra al arrancar.

### Borrado lógico

En `asignaciones_horario`, `cambios_horario`, `horario_dias`, `fechas_calendario` y `roles_empleados`, borrar conserva la fila:

| Columna | Guarda |
|---|---|
| `estatus` | 1 activo, 0 inactivo |
| `borrado_en`, `id_borrado_por` | Cuándo se borró y qué empleado lo hizo |
| `motivo_borrado` | La razón. Solo en `asignaciones_horario` y `cambios_horario` |

- `ConBorradoLogico` agrega las columnas y un filtro: ninguna consulta de EF devuelve lo borrado. El SQL directo debe filtrar `estatus = 1`.
- Se borra con `Borrar(new Borrado(...))`, nunca con `ExecuteDelete`. Los índices únicos solo revisan lo activo.
- `horarios`, `roles_catalogo`, `motivos_permiso` y `detalle_departamentos_jefes` se dan de baja con su propia columna.
- Borrar a un empleado sin historial sí elimina sus filas de `roles_empleados`. No se borra a quien borró datos de otros (409).

## Piezas compartidas

Revisa esta lista antes de crear algo nuevo.

| Necesidad | Pieza |
|---|---|
| Leer y validar parámetros y cuerpos | `Shared/Entrada.cs` |
| Distinguir en un `PATCH` lo no enviado de `null` | `Shared/Campo.cs` |
| Listar, buscar, crear, editar y borrar un registro | `Shared/Repositorio.cs` |
| Guardar todo o nada | `Shared/Transacciones.cs` |
| Borrar sin perder la fila | `Shared/BorradoLogico.cs` |
| Hacer esperar a cambios simultáneos | `Shared/Bloqueos.cs` |
| Paginar y buscar sin acentos | `Shared/Pagina.cs` y `Shared/Consultas.cs` |
| Normalizar y validar correos | `Shared/Correo.cs` |
| «Hoy» en la empresa | `Shared/FechaLocal.cs` |
| Traducir una excepción a HTTP | `Core/Errores.cs` |
| Documentar rutas en Swagger | `Core/Documentacion.cs` |
| Exigir un permiso | `Modules/Roles/Presentation/RequierePermiso.cs` |
| Registrar una acción sensible | `Modules/Auditoria/Presentation/Auditar.cs` |

## Decisiones

| Decisión | Motivo | Costo |
|---|---|---|
| Un solo proyecto | Los módulos se necesitan entre sí | El compilador no separa las capas; lo hace una prueba |
| Puertos entre módulos | Las reglas se prueban sin base de datos y sin otros módulos | Una interfaz y un adaptador por necesidad |
| Sesión en la base, sin JWT ni caché | Una baja o un cambio de permisos se aplica en la siguiente petición | Consultas a la base en cada petición |
| Permiso y alcance separados | RH cambia permisos sin publicar código; a quién se ve depende del rol base y las jefaturas | Hay que comprobar los dos |
| Lector de entradas propio | El contrato pide todos los errores juntos, con el formato de FastAPI | Mantenerlo |
| Saldo calculado, no guardado | Se puede explicar con sus movimientos | Se recalcula en cada consulta |
| Sin MediatR, AutoMapper ni FluentValidation | Los dos primeros, por licencia; el tercero no reúne los errores de tipo | Mapeos a mano |
| Auditoría fuera de la transacción | Se conservó el comportamiento anterior | Si el proceso cae en medio, falta ese registro; ver [`pendientes.md`](pendientes.md) |

## Pruebas

| Tipo | Qué comprueba | Cómo se ejecuta |
|---|---|---|
| Unitarias y arquitectura | Reglas, casos de uso y dependencias entre capas | `docker compose run --rm sdk dotnet test` |
| Contrato, comandos y concurrencia | La API en marcha contra SQL Server, en la base `certus_contrato` | `docker compose --profile contrato build` y `docker compose run --rm contrato` |

El segundo comando ejecuta todas. GitHub Actions lo repite en cada pull request.

## Agregar un módulo

1. Crea `Modules/<Módulo>/` con las capas que necesite.
2. En `Presentation`, escribe `Add<Módulo>` para sus servicios y `Map<Módulo>` para sus rutas, con `MapRecurso`. Invócalos en
   `Program.cs`.
3. Registra sus excepciones de dominio en `Core/Errores.cs`. Sin eso responden 500.
4. Si agrega un permiso, súmalo a `Modules/Roles/Domain/Permiso.cs` y avisa al frontend, que repite la lista. Los roles ya editados no lo
   reciben solos.
5. Si toca datos sensibles, agrega su acción a `Accion` y regístrala con `Auditar`.
6. Si necesita tablas, propón el cambio y genera la migración como indica el [`README`](../README.md#base-de-datos).
7. Agrega sus pruebas en `tests/Certus.Tests/Modulos/` y `Contrato/`: 401, 403 y el alcance de cada rol.
8. Documéntalo en [`modulos.md`](modulos.md).
