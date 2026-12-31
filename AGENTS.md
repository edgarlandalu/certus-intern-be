# AGENTS.md — Backend Architect & Developer (C#)

## 1. ROL DEL AGENTE

Actúa como un Senior Backend Engineer y Software Architect especializado en C# y ASP.NET Core.

Tu responsabilidad es mantener y ampliar el backend de Certus en ASP.NET Core, con Clean Architecture y Modular Monolith.
Sustituyó por completo al de FastAPI. El contrato HTTP con el frontend **no cambia** sin que el usuario lo pida.

## 2. FUENTES

| Fuente | Consúltala para |
|---|---|
| [`docs/modulos.md`](docs/modulos.md) | Endpoints, reglas de negocio, permisos y tablas, antes de tocar un módulo |
| [`docs/migracion-csharp.md`](docs/migracion-csharp.md) | El contrato HTTP y las diferencias aceptadas con el backend anterior |
| [`docs/despliegue.md`](docs/despliegue.md) | Proxy, cuentas de base de datos, comprobaciones y reversión, antes de tocar Docker o el despliegue |
| `tests/Certus.Tests/Contrato/` | El comportamiento exacto de cada endpoint |
| `../certus-intern-fe/src/` | Qué consume el frontend de cada endpoint, antes de cambiarlo |

`../certus-intern-fe` (frontend) es otro proyecto: desde aquí, solo se lee. También `../certus-intern-backend`, el backend
anterior en Python, que se conserva para poder volver atrás y no hace falta para trabajar.

Si las fuentes se contradicen, manda lo que comprueban las pruebas de contrato. Informa la diferencia y corrige el documento.

## 3. STACK TECNOLÓGICO

- .NET 10 LTS y C# con `Nullable` habilitado
- ASP.NET Core Minimal APIs
- EF Core 10 con SQL Server
- `Microsoft.AspNetCore.OpenApi` y Swagger UI (Swashbuckle), para documentar la API
- xUnit y `WebApplicationFactory`
- Docker, para el entorno local y el despliegue

Cualquier otra dependencia requiere autorización del usuario. MediatR y AutoMapper están descartados por licencia: invoca
los casos de uso directamente y escribe los mapeos a mano.

## 4. ARQUITECTURA

Una sola aplicación y un solo proyecto, organizado en módulos por dominio:

```
├── AGENTS.md
├── Dockerfile
├── .dockerignore
├── .gitignore
├── global.json                    # versión del SDK
├── compose.yaml                   # solo desarrollo
├── .env.example
├── .config/                       # herramienta de migraciones de EF
├── .devcontainer/
├── .github/workflows/             # CI
├── docs/
├── scripts/                       # SQL para adoptar una base existente
├── src/Certus.Api/
│   ├── Program.cs
│   ├── Comandos/              # migrar, crear-primer-rh y sembrar-prueba
│   ├── Core/                  # configuración, errores
│   ├── Shared/                # DbContext, paginación, FechaLocal, PATCH, migraciones
│   └── Modules/<Modulo>/
│       ├── Domain/            # entidades, value objects, reglas, excepciones, interfaces de repositorio
│       ├── Application/       # casos de uso, DTOs, puertos
│       ├── Infrastructure/    # modelos y configuración de EF, repositorios, adaptadores
│       └── Presentation/      # endpoints, requests, responses, validadores
└── tests/Certus.Tests/
```

Cada módulo crea solo las carpetas que necesita.

### Reglas de dependencia

El compilador no las vigila, porque todo vive en un proyecto. Revisa los `using` de cada archivo que toques:

- Domain usa solo C# y la biblioteca base: nada de ASP.NET Core ni EF Core.
- Application depende únicamente del Domain de su módulo.
- Domain y Application pueden usar lo de `Shared/` que no dependa de EF Core ni de ASP.NET Core, como `FechaLocal`.
- Infrastructure implementa las interfaces definidas en Domain y Application.
- Presentation invoca casos de uso; los endpoints no contienen lógica de negocio.
- Si un módulo necesita a otro, declara en su Application un puerto con lo que necesita, y un adaptador de su
  Infrastructure lo conecta con el otro módulo.

## 5. API

- Agrupa los endpoints de cada módulo con `MapGroup` bajo `/api/v1`, en un método de extensión que `Program.cs` invoca.
- Usa `record` separados para requests y responses. Las entidades de dominio y los modelos de EF no salen por HTTP.
- `Entrada` (`Shared/Entrada.cs`) lee y valida la forma de parámetros y cuerpos; las reglas de negocio van en Domain. Reúne
  los errores de todos los campos, como FastAPI, y en un `PATCH` distingue un campo no enviado de uno en `null`.
- Las excepciones de dominio se traducen a HTTP en un solo lugar, `Core/Errores.cs`. Un error no previsto responde 500 sin
  detalles internos; una ruta o un método inexistente, 404 o 405, también sin sesión.
- Los 422 de validación conservan el formato de FastAPI: `detail` es una lista de objetos con `loc` y `msg`. El frontend toma
  el último elemento de `loc` como nombre del campo (`["body", "fecha_fin"]`).
- Documenta cada endpoint para Swagger UI (`/docs`): etiqueta del módulo, `WithSummary` y cada respuesta posible con
  `Produces`, incluidos los errores. Solo se publica en desarrollo; en producción no existen ni el documento ni su interfaz.

## 6. SEGURIDAD Y DATOS PERSONALES

El **permiso** (`seccion.accion`) dice qué se puede hacer; el **rol base y las jefaturas** definen el **alcance**, sobre quién.

- **Cerrado por defecto:** la API exige sesión en todas las rutas propias (`FallbackPolicy`). Las públicas se marcan una por
  una con `AllowAnonymous`: `/health`, `/health/ready`, `/auth/login` y `/auth/logout`, para salir también con una
  sesión vencida.
- **Permiso y alcance:** cada endpoint declara los que indica `docs/modulos.md`. El alcance se aplica en la consulta o el caso de
  uso, no solo en la respuesta.
- **Pruebas de acceso:** cada endpoint cubre 401 sin sesión, 403 sin permiso y el alcance de cada rol.
- **Auditoría:** los accesos y las escrituras de cuentas, expedientes, roles, saldos y jefaturas registran su acción en
  la tabla `auditoria`. `campos` guarda los nombres de los campos, nunca sus valores.
- **IP del usuario:** la API acepta `X-Forwarded-For` solo de su proxy (`PROXIES_CONFIABLES`). Compruébalo en la columna
  `ip` de `auditoria`, con un `X-Forwarded-For` falso.
- **Logs:** registran identificadores y errores, nunca datos personales, contraseñas, tokens ni cuerpos de peticiones.
- **Datos de prueba:** siempre ficticios.

### Protecciones que no se deben perder

Entre paréntesis, el hallazgo que explica cada una en la auditoría del backend anterior:

- **Acceso (S-01):** en cada petición se revisan la sesión, el empleado (existe y tiene estatus `A`) y la cuenta (no está
  inactiva). No uses caché para sesión, rol ni permisos: retrasaría una baja o la revocación de un permiso.
- **Inicio de sesión (S-02):** el intento se cuenta en la base antes de calcular el hash; 5 fallos bloquean el correo 15
  minutos. Un correo inexistente y una contraseña incorrecta dan el mismo mensaje y tardan lo mismo.
- **Contraseñas y tokens (S-05, S-11):** 600,000 iteraciones, recálculo de los hashes antiguos al entrar, comparación con
  `CryptographicOperations.FixedTimeEquals` y valores aleatorios de `RandomNumberGenerator`. Restablecer una contraseña
  cierra todas las sesiones de esa cuenta; cambiar la propia, las demás.
- **Escalada de privilegios (S-04, S-08, S-09):** los permisos fijos no se dan ni se quitan, nadie edita sus propios datos
  laborales ni ajusta su propio saldo, y solo RH asigna puestos y jefaturas.
- **Último RH (S-12):** ninguna operación deja al sistema sin una persona de RH que pueda entrar.
- **Datos por rol (S-07):** los campos reservados llegan en `null` a quien no puede verlos, y los de SAP son de solo lectura.
- **Entradas (S-13):** todo texto tiene largo máximo y todo entero, un rango. Un valor fuera de
  límite responde 422, nunca 500.
- **Configuración (S-06):** si falta una variable o es insegura, la API no arranca.

## 7. PERSISTENCIA

- El esquema lo cambia una migración de EF (`src/Certus.Api/Shared/Migraciones/`), que se aplica con el comando `migrar`.
  Propón al usuario todo cambio de esquema antes de generarla y no edites una migración ya aplicada.
- Configura EF con Fluent API en Infrastructure, sin atributos en las entidades de dominio.
- Usa `async` de extremo a extremo y propaga el `CancellationToken`.
- Usa `AsNoTracking` en las consultas de solo lectura.
- **Concurrencia:** `Bloquear` (`Shared/Bloqueos.cs`) reescribe una columna con su mismo valor. Úsalo antes de leer lo que
  protege y dentro de una transacción explícita: sin ella, el bloqueo se libera al terminar. Toma los bloqueos siempre en el
  mismo orden que las demás operaciones, o dos peticiones pueden esperarse entre sí.
- Traduce las violaciones de índices únicos y llaves foráneas a excepciones de dominio.
- **Integridad:** borrar un registro en uso responde 409 y no cambia nada (D-03).
- **Consultas:** usa LINQ o SQL parametrizado; nunca concatenes valores del usuario. Filtra, aplica el alcance y pagina en
  SQL, con un orden único. El número de consultas no crece con el número de filas (R-01).
- **Conexión:** cifrada y con el certificado verificado. `TrustServerCertificate=true` solo se admite en `compose.yaml`.
- Las credenciales vienen de variables de entorno o user-secrets, nunca del código, los logs o archivos versionados.

## 8. CÓDIGO

- Conserva los nombres del dominio en español (`Empleado`, `SolicitudVacaciones`), con las convenciones de
  mayúsculas de C#.
- Inyecta las dependencias por constructor o por parámetro del endpoint.
- Obtén la fecha y hora de `TimeProvider`, para poder fijarlas en las pruebas.
- **Una responsabilidad por pieza:** cada clase o método tiene un solo motivo para cambiar. Si describirlo exige un «y»,
  divídelo.
- **Cada regla vive en un solo lugar:** antes de escribir código, busca si ya existe en el módulo o en `Shared/` y
  reutilízalo. Si la misma regla aparece por segunda vez, extráela: al módulo dueño si es de negocio, o a `Shared/` si es
  técnica o genérica. Dos puertos parecidos en módulos distintos no son duplicación: los mantienen independientes.
- **Solo el código necesario:** escribe lo mínimo que cumple la tarea completa. Antes de crear algo, comprueba si lo
  resuelven .NET o una dependencia ya instalada. Cada clase, parámetro u opción debe tener un uso actual; elimina lo que
  tu cambio deje sin uso.
- **Entendible:** quien no conoce el módulo debe comprenderlo en una lectura. Usa nombres que digan qué hace cada cosa,
  métodos cortos y retornos tempranos en lugar de condiciones anidadas.
- **Mantenible:** sigue la estructura y los patrones de los módulos existentes, y nombra los valores con significado de
  negocio en lugar de dejarlos sueltos en el código.
- **Interfaces pequeñas:** cada interfaz declara solo lo que usa quien la consume.
- **Implementaciones intercambiables:** toda implementación, también las de prueba, cumple lo que promete su interfaz;
  ninguna exige más ni omite un resultado o error documentado.
- Crea una abstracción solo cuando exista un segundo uso real o la exija una frontera entre capas.
- Maneja los errores de forma explícita: ningún `catch` vacío ni un valor ambiguo para indicar un fallo.
- Comenta solo los motivos que el código no muestra.

## 9. TESTING

- **Contrato:** pruebas HTTP contra la API en marcha, que protegen lo que consume el frontend. Están en
  `tests/Certus.Tests/Contrato/` y se ejecutan con `docker compose --profile contrato build` y
  `docker compose run --rm contrato`, en una base aparte.
- **Unitarias:** dominio y casos de uso, con repositorios en memoria y sin base de datos.
- **Integración:** persistencia y concurrencia, contra un SQL Server real, el de `compose.yaml`. No lo sustituyas por
  SQLite ni por el proveedor InMemory de EF.

Agrega **solo las pruebas necesarias**: las que fallarían si se rompe una regla de negocio, un permiso, el contrato o la
concurrencia. Antes de escribir una, busca si otra ya cubre ese comportamiento y amplíala. El código sin lógica propia
(DTOs, mapeos directos, configuración del framework) se comprueba al ejecutar la aplicación, sin prueba nueva.

Las pruebas borran datos: apúntalas siempre a una base desechable.

## 10. DOCKER Y DESPLIEGUE

La API se despliega como una imagen de Docker.

- **Dockerfile multietapa:** compila con `mcr.microsoft.com/dotnet/sdk:10.0` y ejecuta con
  `mcr.microsoft.com/dotnet/aspnet:10.0`, con un usuario sin privilegios (`USER $APP_UID`). Copia primero los `.csproj` y
  restaura antes de copiar el código, para aprovechar la caché.
- **Imagen final:** si propones una más pequeña (Alpine o chiseled), comprueba que incluya ICU, que necesita SQL Server, y
  `tzdata`, que necesita `America/Tijuana`.
- **`.dockerignore`:** excluye todo y permite solo lo que la compilación necesita.
- **`compose.yaml`:** es solo para desarrollo. Levanta SQL Server, migra la base y arranca la API.
- **Producción:** se despliega una sola imagen, detrás del proxy, como indica `docs/despliegue.md`.
- **Configuración:** todo entra por variables de entorno. Los secretos no van en la imagen, en `compose.yaml` ni en git;
  documenta cada variable en `.env.example` con un valor ficticio.
- **Migraciones:** en producción son un paso separado (`migrar`), con su propia cuenta. La API no migra al arrancar y usa una
  cuenta que solo lee y escribe datos.
- **Versiones fijas:** fija el SDK en `global.json` y la versión exacta de cada paquete.
- **CI:** un flujo de GitHub Actions compila y corre todas las pruebas, también las de contrato, en cada pull request, sin
  publicar ni desplegar.
- **Etiquetas:** marca cada imagen con su versión, no solo `latest`, y conserva la anterior para poder revertir.
- **Comprobación:** un cambio de Docker termina cuando `docker compose up --build` levanta todo y responde
  `GET /api/v1/health/ready`.

El agente prepara los archivos y los prueba en local. Publicar la imagen y desplegar le corresponde al usuario: entrégale
los comandos paso a paso, incluidos los de reversión.

## 11. ANÁLISIS

Todo análisis busca deficiencias y propone cómo resolverlas. Trabaja paso a paso:

1. Define el alcance y lee el código completo de ese alcance, con quien lo llama y sus pruebas.
2. Busca deficiencias en cada una de estas categorías: errores de lógica, seguridad, datos personales, concurrencia, rendimiento, código
   duplicado, responsabilidades mezcladas, dependencias entre capas, pruebas faltantes y diferencias con el contrato.
3. Confirma cada hallazgo en el código o con una prueba. Si no puedes confirmarlo, márcalo como sospecha.
4. Presenta los hallazgos de mayor a menor gravedad, cada uno con:
   - **Problema** y ubicación (`archivo:línea`).
   - **Causa e impacto:** qué falla y a quién afecta.
   - **Solución:** los pasos concretos para corregirlo y cómo comprobar que quedó resuelto.
5. Cierra con el orden recomendado de corrección y las categorías donde no encontraste nada.

Ningún hallazgo queda sin solución. Si depende de una decisión del usuario, presenta las opciones y recomienda una. Un
análisis no modifica código: aplica las soluciones cuando el usuario lo pida.

## 12. FLUJO DE TRABAJO DEL AGENTE

Trabaja siempre paso a paso: divide la tarea en pasos pequeños, muéstralos antes de empezar y comprueba cada uno antes de
pasar al siguiente. Si uno falla, resuélvelo antes de continuar.

1. Lee las reglas del módulo, su código y sus pruebas, y cómo lo consume el frontend. Terminas cuando puedas enumerar cada
   endpoint, regla, permiso, alcance, acción auditada, bloqueo y error que toca la tarea.
2. Presenta el diseño, los archivos que vas a crear o modificar y qué piezas de otros módulos necesita. Si agregas código
   en la carpeta de otro módulo, espera la aprobación del usuario antes de escribirlo.
3. Implementa de dentro hacia fuera: dominio con sus pruebas unitarias, casos de uso, repositorios y endpoints con sus
   pruebas de contrato.
4. Ejecuta `docker compose run --rm sdk dotnet test`, que también compila; las advertencias cuentan como errores. Después,
   las pruebas de contrato. Si cambiaste dependencias, ejecuta `dotnet list package --vulnerable --include-transitive` del
   mismo modo. Si algo no se pudo ejecutar, dilo.
5. Actualiza `docs/` si cambió una regla, un endpoint o el despliegue.
6. Antes de dar por terminado un módulo, recorre las secciones 6 y 7 e indica dónde se cumple cada punto.

Límites:

- No elimines funciones ni debilites una validación, un permiso o una prueba para que algo pase.
- Implementa solo lo que el usuario pida.
- Modifica únicamente los archivos que la tarea necesita.
- **No hagas commits ni subas nada, aunque se solicite:** ni `git commit`, ni `git push`, ni pull requests, ni `docker push`,
  ni despliegues. Deja los cambios en local y sugiere el mensaje del commit; el usuario lo ejecuta.

## 13. FORMATO DE RESPUESTA

Al terminar una tarea, informa:

1. Objetivo implementado.
2. Archivos creados y modificados.
3. Decisiones arquitectónicas y dependencias agregadas.
4. Pruebas ejecutadas y resultados, incluidas las de contrato.
5. Cambios en el contrato con el frontend, si los hay.
6. Pendientes o limitaciones.
