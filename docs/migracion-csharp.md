# Plan de migración a C#

> **Estado:** exploratorio, escrito el 2026-12-29. Nadie ha pedido ni aprobado la migración; el backend vigente
> es el de Python. Las reglas para trabajar en este proyecto están en [`AGENTS.md`](../AGENTS.md).

**Objetivo:** pasar el backend de FastAPI a ASP.NET Core módulo por módulo, sin cambios en el frontend.

**Referencia:** el proyecto `certus-intern-backend`, en una carpeta hermana. Su organización está en
[`arquitectura.md`](../../certus-intern-backend/docs/arquitectura.md) y las reglas de cada módulo, en
[`modulos.md`](../../certus-intern-backend/docs/modulos.md).

## Estrategia

La API de C# se pone delante, en la misma URL. Atiende lo ya migrado y reenvía lo demás a FastAPI:

```
Front ──> API C# ──┬── módulo migrado ────> SQL Server
                   └── lo demás (YARP) ──> FastAPI ──> SQL Server
```

- Las sesiones están en la tabla `sesiones`, así que un mismo token sirve en los dos backends.
- Cada módulo se activa por configuración. Si falla, se desactiva y Python lo vuelve a atender.

## Stack

| Necesidad | Elección |
|---|---|
| Plataforma | .NET 10 LTS, ASP.NET Core Minimal APIs |
| Datos | EF Core 10 con SQL Server |
| Validación | Lector propio (`Shared/Entrada.cs`) |
| Reenvío a Python | YARP |
| Pruebas | xUnit, `WebApplicationFactory` y Testcontainers |

Sin MediatR ni AutoMapper: no hacen falta y sus versiones nuevas tienen licencia comercial. Sin FluentValidation: valida
después de convertir el JSON, que se detiene en el primer tipo incorrecto, y el contrato pide todos los errores juntos.

## Estructura

```
src/Certus.Api/
├── Program.cs
├── Core/       # configuración, errores
├── Shared/     # DbContext, paginación, FechaLocal, PATCH
└── Modules/<Modulo>/{Domain,Application,Infrastructure,Presentation}
tests/Certus.Tests/
```

Un solo proyecto, no uno por módulo: `empleados` y `organizacion`, y también `auth` y `roles`, dependen entre sí, y .NET
no permite referencias circulares entre proyectos.

## Fases

| # | Fase | Qué incluye | Termina cuando |
|---|---|---|---|
| 0 | Contrato | Guardar el OpenAPI y escribir pruebas HTTP que corran contra ambos backends | Pasan contra Python |
| 1 | Base | Reenvío, CORS, errores, `/health` y modelos EF generados desde la base | El front funciona a través de C# con todo reenviado |
| 2 | Identidad, solo lectura | Validar el token; resolver rol, permisos y alcance; escribir la auditoría | Un token emitido por Python da el mismo alcance en C# |
| 3 | `calendario` | Piloto pequeño para probar todo el proceso | Se activó y se desactivó sin afectar al front |
| 4 | `organizacion` | Departamentos, puestos, oficinas y jefes | Pasa el contrato |
| 5 | `perfiles` | CRUD | Pasa el contrato |
| 6 | `empleados` | Alcance por rol, filtros y campos reservados | Pasa el contrato con cada rol |
| 7 | `usuarios` | Listados y edición | Pasa el contrato |
| 8 | `roles`, escritura | Catálogo, permisos y la regla del último RH | Pasan el contrato y las pruebas de concurrencia |
| 9 | `auth`, escritura | Login, bloqueo por intentos, contraseñas y `/empleados/{id}/acceso` | Entran las cuentas existentes, también con hash antiguo |
| 10 | `vacaciones` | Saldo, solicitudes, aprobaciones y motivos | Pasan el contrato y las pruebas de concurrencia |
| 11 | Cierre | Portar `crear_primer_rh` y `seed_vacaciones`, retirar Python y crear la migración inicial de EF | Nada se reenvía a FastAPI |

### Ciclo de cada módulo

1. Escribir sus pruebas de contrato y pasarlas contra Python.
2. Portar el dominio junto con sus pruebas unitarias.
3. Portar los casos de uso y después los repositorios.
4. Crear los endpoints y pasar las mismas pruebas de contrato contra C#.
5. Activarlo y conservar la versión de Python hasta la fase 11.

### Avance (2026-12-30)

- **Fase 0:** los contratos de `calendario`, `organizacion`, `perfiles`, `empleados`, `usuarios`, `roles`, `auth` y
  `vacaciones` corren contra ambos backends.
- **Fase 1:** completa, salvo los modelos de EF, que se agregan con el módulo que los usa.
- **Fase 2:** completa: sesión, permisos, alcance por rol y auditoría de los módulos activos.
- **Fase 3:** `calendario` activo en desarrollo y pasa el contrato. Desde el frontend funciona la lectura; falta crear,
  editar y borrar una fecha, y desactivar y reactivar el módulo.
- **Fase 4:** `organizacion` activo en desarrollo y pasa el contrato. Desde el frontend funcionan la lectura de sus cuatro
  pantallas y el alta de departamentos; faltan las demás escrituras y el 409 al borrar un registro en uso.
- **Fase 5:** `perfiles` activo en desarrollo y pasa el contrato. Falta probarlo desde el frontend.
- **Fase 6:** `empleados` activo en desarrollo y pasa el contrato con cada rol. Falta probarlo desde el frontend.
- **Fase 7:** `usuarios` activo en desarrollo y pasa el contrato. Falta probarlo desde el frontend.
- **Fase 8:** `roles` activo en desarrollo; pasa el contrato y las pruebas de concurrencia. Falta probarlo desde el
  frontend.
- **Fase 9:** `auth` activo en desarrollo, con `/empleados/{id}/acceso`; pasa el contrato y las pruebas de concurrencia, y
  entra una cuenta con hash antiguo. Desde el frontend funcionan entrar y salir; faltan cambiar y restablecer una
  contraseña, dar acceso y el bloqueo por intentos.
- **Fase 10:** `vacaciones` activo en desarrollo; pasa el contrato y las pruebas de concurrencia. Falta probarlo desde el
  frontend.

## Contrato que no debe cambiar

- **JSON:** `snake_case`; fechas con hora en UTC con `Z`; fechas sin hora como `YYYY-MM-DD`.
- **Errores:** `{"detail": "..."}` con los códigos de `EXCEPCIONES_POR_ESTATUS` (`app/core/exceptions.py`).
- **Errores de validación:** 422 con una lista en `detail`. ASP.NET usa otro formato, hay que convertirlo.
  El frontend lee `loc` y `msg` de cada elemento.
- **`PATCH`:** distingue un campo no enviado de uno enviado como `null` y exige al menos uno. En C# requiere un tipo
  propio.
- **Listados:** `limit`, `offset` y la cabecera `X-Total-Count`, también expuesta en CORS.
- **Rutas:** prefijo `/api/v1`, con y sin barra final.
- **Contraseñas:** `iteraciones$salt$digest`, PBKDF2-SHA256; los hashes antiguos, `salt$digest`, usan 100,000 iteraciones.
  El salt se usa como texto UTF-8, sin decodificar el hexadecimal.
- **Sesiones:** se guarda el SHA-256 del token en hexadecimal, nunca el token.
- **Fecha local:** `America/Tijuana`.

**Diferencias aceptadas**

- C# responde 422 a una fecha enviada como número y a un entero enviado como texto o booleano; Python
  los convierte. El frontend no los envía.
- **Correos:** C# aplica las reglas de `email-validator` sin la librería. Responde 422 a `Ana <ana@certus.mx>`, del que
  Python extrae el correo; usa un solo mensaje, sin el motivo; no revisa la dirección de escritura en dominios árabes o
  hebreos; y lista una cuenta con un correo inválido ya guardado, que en Python haría fallar el listado.
- **Roles:** C# bloquea el rol antes de cambiarlo, asignarlo o darlo de baja. Python no, así que dos cambios simultáneos
  pueden pisarse. En `PUT /roles/empleados/{id}`, sin permiso C# responde 403 aunque los datos sean inválidos; Python, 422.
- **Auth:** C# abre la sesión solo si la contraseña sigue siendo la que verificó; en Python, la de quien entra mientras RH
  la restablece puede quedar abierta. `POST /auth/login/token` no se porta: solo lo usa la documentación de FastAPI, que lo
  atiende hasta la fase 11.
- **Vacaciones:** C# bloquea al empleado también al cancelar. Python no, así que cancelar mientras se solicita o se ajusta
  el saldo de esa persona puede responder 500, sin guardar nada. C# solo acepta `true` o `false` en los campos booleanos;
  Python convierte textos y números.

## Reglas durante la convivencia

1. Solo Alembic modifica el esquema hasta la fase 11.
2. Un módulo activo en C# ya no recibe cambios en Python.
3. CORS se responde en un solo lugar, para no duplicar cabeceras.
4. Las pruebas de concurrencia corren contra un SQL Server real.

## Riesgos y pendientes

- Las pruebas de API actuales no sirven directamente contra C#: sustituyen dependencias internas de FastAPI. Por eso la
  fase 0 es indispensable.
- Falta revisar qué respuestas usa el frontend en cada módulo; se hace al empezar su fase. El formato de los errores ya se
  revisó (`certus-intern-fe/src/core/http/interceptors.ts`).
- Falta revisar en detalle las reglas de cada módulo; se hace al empezar su fase.
- Al desplegar: definir `PROXIES_CONFIABLES` con la red del proxy; sin ella, la auditoría guarda la IP del proxy.
- Antes de empezar: confirmar quién mantendrá el sistema, si hay una plantilla de la empresa y dónde se desplegará.
