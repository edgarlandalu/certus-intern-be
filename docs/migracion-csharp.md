# Plan de migración a C#

> **Estado:** terminada en el código el 2026-12-30: la API de C# atiende todo y ya no necesita el proyecto de Python. Falta
> probar varios flujos desde el frontend y desplegar. Este documento conserva cómo se hizo y el contrato que sigue vigente.

**Objetivo:** pasar el backend de FastAPI a ASP.NET Core módulo por módulo, sin cambios en el frontend.

Las reglas de cada módulo están en [`modulos.md`](modulos.md) y las de trabajo, en [`AGENTS.md`](../AGENTS.md).

## Estrategia

Durante la migración, la API de C# estuvo delante, en la misma URL. Atendía lo ya migrado y reenviaba lo demás a FastAPI:

```
Front ──> API C# ──┬── módulo migrado ────> SQL Server
                   └── lo demás (YARP) ──> FastAPI ──> SQL Server
```

- Las sesiones están en la tabla `sesiones`, así que un mismo token servía en los dos backends.
- Cada módulo se activaba por configuración, para poder devolverlo a Python si fallaba.

## Stack

| Necesidad | Elección |
|---|---|
| Plataforma | .NET 10 LTS, ASP.NET Core Minimal APIs |
| Datos | EF Core 10 con SQL Server |
| Validación | Lector propio (`Shared/Entrada.cs`) |
| Reenvío a Python | YARP, retirado en la fase 11 |
| Pruebas | xUnit, `WebApplicationFactory` y SQL Server en Docker |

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
  entra una cuenta con hash antiguo. Desde el frontend funcionan entrar y salir; también cambiar y restablecer una
  contraseña; faltan dar acceso y el bloqueo por intentos.
- **Fase 10:** `vacaciones` activo en desarrollo; pasa el contrato y las pruebas de concurrencia. Desde el frontend
  funcionan las consultas, el ajuste de saldo, solicitar y aprobar un paso; faltan la aprobación final, rechazar, cancelar y
  los motivos.
- **Fase 11A:** EF crea el mismo esquema y los mismos datos iniciales que Alembic, y toda la suite pasa sobre una base
  creada solo con C#. `crear_primer_rh` y `seed_vacaciones` ya son comandos de la imagen. La base de desarrollo ya la
  controla EF.
- **Fase 11B:** se retiraron el reenvío, YARP y FastAPI. Todo levanta y pasa en una carpeta sin el proyecto de Python, y las
  pruebas de contrato quedan como regresión, también en la CI. Lo que falta probar desde el frontend, según las fases
  anteriores, sigue pendiente.

## Contrato que no debe cambiar

- **JSON:** `snake_case`; fechas con hora en UTC con `Z`; fechas sin hora como `YYYY-MM-DD`.
- **Errores:** `{"detail": "..."}` con los códigos de `ManejadorDeExcepciones` (`Core/Errores.cs`). Una ruta inexistente
  responde 404 `Not Found` y un método inexistente, 405 `Method Not Allowed`, también sin sesión.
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

**Diferencias aceptadas** (Python se refiere al backend anterior)

- C# responde 422 a una fecha enviada como número y a un entero enviado como texto o booleano; Python
  los convierte. El frontend no los envía.
- **Correos:** C# aplica las reglas de `email-validator` sin la librería. Responde 422 a `Ana <ana@certus.mx>`, del que
  Python extrae el correo; usa un solo mensaje, sin el motivo; no revisa la dirección de escritura en dominios árabes o
  hebreos; y lista una cuenta con un correo inválido ya guardado, que en Python haría fallar el listado.
- **Roles:** C# bloquea el rol antes de cambiarlo, asignarlo o darlo de baja. Python no, así que dos cambios simultáneos
  pueden pisarse. En `PUT /roles/empleados/{id}`, sin permiso C# responde 403 aunque los datos sean inválidos; Python, 422.
- **Auth:** C# abre la sesión solo si la contraseña sigue siendo la que verificó; en Python, la de quien entra mientras RH
  la restablece puede quedar abierta. `POST /auth/login/token` no se portó: solo lo usaba la documentación de FastAPI.
- **Vacaciones:** C# bloquea al empleado también al cancelar. Python no, así que cancelar mientras se solicita o se ajusta
  el saldo de esa persona puede responder 500, sin guardar nada. C# solo acepta `true` o `false` en los campos booleanos;
  Python convierte textos y números.

## Volver a Python

Es posible mientras `Inicial` sea la única migración de EF: Python lee el mismo esquema. Por eso conviene conservar su última
imagen y su proyecto hasta que C# lleve un tiempo estable en producción. La siguiente migración cierra esa vuelta.

## Pendientes

- Probar desde el frontend lo que falta, según el avance.
- `test:contrato` del frontend todavía levanta el backend de Python; hay que apuntarlo a esta API.
- Al desplegar: seguir [`despliegue.md`](despliegue.md) y definir `PROXIES_CONFIABLES`; sin ella, la auditoría guarda la IP del
  proxy.
- Confirmar quién mantendrá el sistema y dónde se desplegará.
