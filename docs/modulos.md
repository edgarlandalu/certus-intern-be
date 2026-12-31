# Módulos del backend

Qué hace cada módulo, qué guarda, qué endpoints ofrece y qué reglas aplica. Las capas y sus dependencias están en
[`arquitectura.md`](arquitectura.md); el paso a paso de cada operación, en [`flujos.md`](flujos.md); los campos exactos de cada
petición, en `/docs`, que se genera del código.

| Módulo | Responsabilidad | Tablas |
|---|---|---|
| [`auth`](#auth) | Acceso, sesiones y contraseñas | `sesiones`, `intentos_login`; usa `usuarios` |
| [`auditoria`](#auditoria) | Rastro de las acciones sensibles | `auditoria` |
| [`usuarios`](#usuarios) | Cuentas del sistema | `usuarios` |
| [`empleados`](#empleados) | Expediente de cada empleado | `empleados` |
| [`organizacion`](#organizacion) | Departamentos, puestos, oficinas y jefes | `departamentos`, `puestos`, `oficinas`, `detalle_departamentos_jefes` |
| [`perfiles`](#perfiles) | Catálogo de perfiles | `perfiles` |
| [`roles`](#roles) | Qué puede hacer cada quien y sobre quién | `roles_catalogo`, `roles_empleados`, `permisos_rol` |
| [`calendario`](#calendario) | Descansos, eventos y cumpleaños | `fechas_calendario` |
| [`vacaciones`](#vacaciones) | Saldo, solicitudes, permisos y aprobación | `solicitudes_vacaciones`, `aprobaciones_vacaciones`, `movimientos_vacaciones`, `motivos_permiso`, `topes_permiso` |
| [`horarios`](#horarios) | Días y horas de trabajo (en desarrollo) | `horarios`, `horario_dias`, `asignaciones_horario`, `cambios_horario` |

**Cómo leer las tablas de endpoints**

- Todas las rutas llevan el prefijo `/api/v1`.
- **Sesión:** basta un token válido. **Alcance:** además hace falta un empleado con rol, y el resultado depende de él.
- Un texto como `empleados.crear` es el permiso exigido. De inicio, solo RH tiene esos permisos.
- Empleados, usuarios y `/vacaciones/solicitudes` aceptan `?limit=` (1 a 100) y `?offset=`. Sin `limit` devuelven todo.
  El encabezado `X-Total-Count` trae el total de todas las páginas, ya con los filtros:
  - `/empleados/`: `buscar` (palabras del nombre completo o del código), `estatus` e `id_departamento`.
  - `/usuarios/`: `buscar` (en el correo) e `id_empleado` (la cuenta de esa persona, o lista vacía).
  - `/vacaciones/solicitudes`: `estatus`, `desde` y `hasta` (las que tocan ese periodo), `id_empleado`, `buscar`
    (palabras del nombre completo) y `tipo` (`VACACIONES` o `PERMISO`). `id_empleado` no amplía el alcance: quien no ve
    todas recibe una lista vacía si pide las de otra persona.
  - `buscar` no distingue mayúsculas ni acentos.

## auth

Da acceso a los empleados, inicia y cierra sesiones y restablece contraseñas. El hash se guarda en
`usuarios.password` y las sesiones, en `sesiones`, con el SHA-256 del token en lugar del token.

| Método | Ruta | Requiere | Resultado |
|---|---|---|---|
| POST | `/auth/login` | Público | Token, `id_usuario`, vencimiento y `debe_cambiar_password` |
| GET | `/auth/me` | Sesión | `id_usuario` |
| POST | `/auth/logout` | Enviar un token, aunque haya vencido | 204 |
| PUT | `/auth/me/password` | Sesión | Cambia mi contraseña y cierra mis demás sesiones |
| POST | `/empleados/{id_empleado}/acceso` | `accesos.administrar` | Crea el usuario del empleado con su contraseña |
| PUT | `/auth/usuarios/{id_usuario}/password` | `accesos.administrar` | Cambia la contraseña y cierra sus sesiones |

**Reglas**

- El token dura 8 horas. Las contraseñas tienen de 8 a 128 caracteres.
- `debe_cambiar_password` es verdadero mientras la contraseña sea la que definió RH. Es un aviso: la API no bloquea al usuario.
- Para cambiar la propia hay que enviar la actual; si no coincide responde 403, no 401, porque la sesión sigue vigente.
- Cada empleado tiene como máximo un usuario. Si no se envía correo, se usa su `correo_empresarial`.
- Solo entra quien tiene un empleado con estatus `A` y una cuenta que no esté inactiva (`usuarios.estatus` nulo o `A`). Se revisa
  en cada petición, así que una baja corta también las sesiones abiertas.
- No se da acceso a un empleado que no esté activo (409).
- Un correo inexistente y una contraseña incorrecta dan el mismo mensaje y tardan lo mismo.
- `/empleados/{id}/acceso` es la única forma de crear una cuenta desde la API.
- Tras 5 intentos fallidos, el correo se bloquea 15 minutos (429), exista o no la cuenta. Entrar reinicia la cuenta de fallos y
  restablecer la contraseña quita el bloqueo.

**Archivos clave:** `Application/Entrar.cs`, `Application/ValidarSesion.cs`, `Domain/Contrasena.cs` y
`Presentation/AutenticacionPorSesion.cs`.

**Límites:** la API no limita los intentos por IP; lo hace el [proxy](despliegue.md#3-proxy).

## auditoria

Guarda quién hizo qué, cuándo y desde qué IP. No tiene endpoints: se consulta en la tabla `auditoria`.

| Acciones | `registro` |
|---|---|
| `acceso.entrar`, `acceso.fallido` | Vacío; en los fallidos, el correo escrito |
| `cuenta.crear`, `.editar`, `.borrar`; `password.cambiar`, `.restablecer` | Id del usuario |
| `empleado.crear`, `.editar`, `.borrar`, `.consultar`, `.listar`; `rol.asignar`, `.quitar`; `saldo.ajustar` | Id del empleado; vacío al listar |
| `jefatura.crear`, `.baja` | Id de la jefatura |

- `campos` guarda los **nombres** de los campos enviados, nunca sus valores, contraseñas ni tokens.
- Ver el expediente propio no se registra, ni lo que se rechaza, salvo los accesos fallidos.
- No tiene llaves foráneas: el rastro queda aunque se borre a la persona.
- **Para registrar otra acción:** agrégala a `Accion` y usa `Auditar` en el endpoint, después del caso de uso.

## usuarios

Administra las cuentas: el correo de acceso y su vínculo con un empleado. Los datos personales están en `empleados`.

| Método | Ruta | Requiere |
|---|---|---|
| GET | `/usuarios/` y `/usuarios/{usuario_id}` | `usuarios.ver` |
| PATCH | `/usuarios/{usuario_id}` | `usuarios.editar` |
| DELETE | `/usuarios/{usuario_id}` | `usuarios.borrar` |

**Reglas**

- El correo es único y se guarda en minúsculas. Es lo único editable.
- La respuesta incluye `id`, `email` e `id_empleado`, nunca el hash.

**Tabla `usuarios`:** `id`, `email`, `id_empleado` (único), `password` (hash), `estatus`, `actualizacion` y
`usuarioNuevo` (la contraseña la definió RH).

## empleados

Guarda el expediente: datos personales, fechas laborales, ubicación en la organización y datos de la integración con SAP.
El sistema solo **almacena** los datos de SAP; no se conecta con él.

| Método | Ruta | Requiere |
|---|---|---|
| GET | `/empleados/` y `/empleados/{id_empleado}` | Alcance |
| POST | `/empleados/` | `empleados.crear` |
| PATCH | `/empleados/{id_empleado}` | `empleados.editar` |
| DELETE | `/empleados/{id_empleado}` | `empleados.borrar` |

**Quién ve a quién**

| Rol base | Empleados visibles |
|---|---|
| `RH` | Todos |
| `GERENTE` | Él, los departamentos a su cargo y los que responden directamente a ellos |
| `COORDINADOR` | Él y los departamentos a su cargo |
| `GERENCIA_GENERAL`, `EMPLEADO` | Solo él mismo |

**Reglas**

- `codigo` es único. Todos los campos son opcionales, como en la tabla de origen.
- Un empleado fuera del alcance responde 404, para no revelar que existe.
- `genero`, `fecha_nacimiento`, `correo_personal`, `alta_imss` y `baja_imss` los ven RH y el propio empleado. Los datos de SAP, solo RH, y
  no se pueden escribir desde la API. A los demás les llegan en `null`.
- `imagen` es una ruta o URL de hasta 500 caracteres, no el archivo.
- Con permiso de edición, un rol distinto de RH solo modifica a **otros** empleados de su área: no puede moverlos fuera de
  ella ni cambiar su propio expediente (403).
- Solo RH asigna o cambia `id_puesto`, porque un puesto puede llevar una jefatura (403).
- Nadie cambia su propia `alta`, `estatus`, `id_puesto` ni `id_departamento`, tampoco RH: lo hace otra persona de RH (403).
- No se puede inactivar ni borrar a la última persona de RH con acceso, ni borrar su cuenta (409).
- No se borra a quien tenga historial de vacaciones, jefaturas, horarios o cambios de roles (409). Se registra su baja con estatus `I`.
- Borrar a un empleado borra también su cuenta de usuario.
- Estatus en uso: `A` activo, `I` inactivo. La API rechaza cualquier otro (422). Un empleado sin estatus no puede
  entrar.

**Datos que usan otros módulos**

| Campo | Para qué |
|---|---|
| `alta` | Antigüedad y saldo de vacaciones |
| `id_departamento` | Ruta de aprobación y visibilidad |
| `id_puesto` | Jefaturas que no nombran a una persona |
| `estatus` | Acceso, cumpleaños y quién puede aprobar |
| `fecha_nacimiento` | Cumpleaños del calendario |

**Límites:** la paginación es opcional: sin `limit`, el listado devuelve a todos.

## organizacion

Define la estructura de la empresa: tres catálogos y las jefaturas.

### Catálogos

`/departamentos`, `/puestos` y `/oficinas` tienen los mismos endpoints:

| Método | Ruta | Requiere |
|---|---|---|
| GET | `/<catálogo>/` y `/<catálogo>/{id}` | Sesión |
| POST | `/<catálogo>/` | `catalogos.crear` |
| PATCH | `/<catálogo>/{id}` | `catalogos.editar` |
| DELETE | `/<catálogo>/{id}` | `catalogos.borrar` |

| Tabla | Campos | Reglas |
|---|---|---|
| `departamentos` | `nombre`, `descripcion` | Nombre único |
| `puestos` | `nombre`, `nivel`, `descripcion` | Nombre único; `nivel` desde 1 |
| `oficinas` | `nombre`, `fecha` | `fecha` la asigna el sistema |

No se borra un catálogo que usen empleados, perfiles o jefaturas (409), aunque la jefatura esté dada de baja.

### Jefes de departamento

La tabla `detalle_departamentos_jefes` indica quién está a cargo de cada departamento y a cuál responde. De ella dependen
la visibilidad de empleados y la aprobación de vacaciones.

| Método | Ruta | Requiere | Resultado |
|---|---|---|---|
| GET | `/departamentos-jefes/` | Sesión | Todas, incluidas las bajas |
| POST | `/departamentos-jefes/` | `jefes.crear` | 201; `fecha_alta` y estatus `A` los pone el sistema |
| DELETE | `/departamentos-jefes/{id_jefe}` | `jefes.dar_de_baja` | Cambia el estatus a `B` y conserva la fila |

- **Quién es el jefe:** la persona de `id_empleado`. Si está vacío, cualquiera que ocupe `id_puesto`. Un puesto genérico
  daría permisos a varias personas; usa puestos específicos o nombra a la persona.
- **Jerarquía:** `id_departamento_responde` es el departamento superior; vacío en la cima. Un departamento sin jefe vigente
  conserva el superior de su última fila.
- **Relevar a un jefe:** registra primero al nuevo y después da de baja al anterior. Al revés, las solicitudes suben de
  nivel mientras no haya jefe. Para corregir la fila de la **misma** persona, hazlo en el orden contrario: no se permite
  repetirla en el departamento.

**La jefatura no asigna el rol.** RH lo hace a mano con esta guía; el jefe de RH conserva `RH`:

| El departamento responde a | Rol que corresponde |
|---|---|
| Ninguno (es la cima) | `GERENCIA_GENERAL` |
| La cima | `GERENTE` |
| Otro departamento, o a sí mismo | `COORDINADOR` |

### Pendiente: capturar las jefaturas reales

Las de la base local son inventadas. Antes de producción:

- [ ] Registrar los departamentos, puestos y empleados reales. Los ID de origen no coinciden con los UUID de este sistema.
- [ ] Obtener las jefaturas vigentes de la base de origen, agregando los nombres para poder relacionarlas:

  ```sql
  SELECT Id_departamento, Id_puesto, Id_departamento_responde, Id_empleado, fechaAlta
  FROM Detalle_Departamentos_Jefes
  WHERE estatus = 'A';
  ```
- [ ] Validarlas con RH, sobre todo quién coordina Desarrollo (0049) y Soporte (0050), y que ninguna cadena pase de tres
  niveles.
- [ ] Registrarlas con la API y asignar los roles. La API guarda la fecha de captura, no la original.
- [ ] Dar de baja las inventadas y quitar las cuentas `@prueba.certus.mx`.

## perfiles

Catálogo que agrupa departamento, puesto y oficina bajo un nombre. **No concede permisos**: eso lo hace `roles`.

| Método | Ruta | Requiere |
|---|---|---|
| GET | `/perfiles/` y `/perfiles/{perfil_id}` | Sesión |
| POST | `/perfiles/` | `catalogos.crear` |
| PATCH | `/perfiles/{perfil_id}` | `catalogos.editar` |
| DELETE | `/perfiles/{perfil_id}` | `catalogos.borrar` |

**Tabla `perfiles`:** `nombre` (único), `id_departamento`, `id_puesto`, `id_oficina`, `estatus`, `fecha` y `actualizacion`.
Las dos últimas las asigna el sistema. Un empleado puede señalar su perfil con `id_perfil`.

## roles

Decide qué puede hacer cada usuario y sobre qué empleados. Todos los demás módulos dependen de él.

| Método | Ruta | Requiere | Resultado |
|---|---|---|---|
| GET | `/roles/` | Sesión | Roles activos |
| GET | `/roles/me` | Sesión | Mi empleado, rol y permisos. Sin rol, valores nulos |
| GET | `/roles/permisos` | `roles.administrar` | Permisos de cada rol |
| POST | `/roles/` | `roles.administrar` | Crea un rol a partir de un rol base |
| PATCH | `/roles/{id_rol}` | `roles.administrar` | Lo renombra |
| DELETE | `/roles/{id_rol}` | `roles.administrar` | Lo da de baja |
| PUT | `/roles/{id_rol}/permisos` | `roles.administrar` | Sustituye su lista completa de permisos |
| GET | `/roles/empleados/{id_empleado}` | Ser ese empleado, o `roles.administrar` | Rol del empleado |
| PUT, DELETE | `/roles/empleados/{id_empleado}` | `roles.administrar` | Asigna, reemplaza o quita el rol |

**Roles**

- Los originales son `RH`, `GERENCIA_GENERAL`, `GERENTE`, `COORDINADOR` y `EMPLEADO`. No se renombran ni se borran.
- Un rol nuevo parte de un **rol base** distinto de RH, que no se puede cambiar. De él hereda a quién ve y qué aprueba. Por
  ejemplo, un «Supervisor» con base `COORDINADOR` se comporta como coordinador, con sus propios permisos.
- En la API, `rol` es siempre el rol base y `nombre`, el texto visible.
- Un empleado tiene un solo rol. Quitárselo es un [borrado lógico](arquitectura.md#borrado-lógico); asignarle otro reemplaza el actual, sin
  conservarlo. No se da de baja un rol asignado (409), y el nombre de uno dado de baja queda reservado.

**Permisos iniciales**

| Sección | Permisos | Quién los tiene de inicio |
|---|---|---|
| Calendario | `calendario.crear`, `.editar`, `.borrar` | RH |
| Empleados | `empleados.crear`, `.editar`, `.borrar` | RH |
| Usuarios | `usuarios.ver`, `.crear`\*\* | RH |
| Usuarios | `usuarios.editar`, `.borrar` | RH, **fijos** |
| Accesos y roles | `accesos.administrar`, `roles.administrar` | RH, **fijos** |
| Catálogos | `catalogos.ver`\*, `.crear`, `.editar`, `.borrar` | RH |
| Jefes | `jefes.ver`\* | RH |
| Jefes | `jefes.crear`, `.dar_de_baja` | RH, **fijos** |
| Vacaciones | `vacaciones.aprobar`\* | Todos menos `EMPLEADO`, **fijo** |
| Vacaciones | `vacaciones.ver_todas`, `.cancelar_aprobadas`, `.ajustar_saldo`, `.administrar_motivos` | RH |
| Horarios | `horarios.administrar`, `.asignar`. El segundo aún no lo exige ningún endpoint | RH |

\* Solo informa al frontend qué mostrar; ningún endpoint lo exige. Quién aprueba depende del rol base y las jefaturas.

\*\* Sin uso: ningún endpoint lo exige y el frontend lo retiró. Las cuentas se crean con `accesos.administrar`.

- Los permisos **fijos** no se pueden dar ni quitar.
- Los cambios se aplican desde la siguiente petición. `permisos_rol` guarda una fila completa por cada cambio, con autor y
  fecha; la más reciente es la vigente.
- Un rol editado no recibe solo los permisos que se agreguen después al código, tampoco RH.
- A la última persona de RH con acceso no se le quita ni cambia el rol (409).

**Archivos clave:** `Domain/Permiso.cs`, `Domain/Alcance.cs`, `Application/ResolverAlcance.cs`,
`Application/ExigirPermiso.cs` y `Application/ProtegerUltimoRh.cs`.

En una base nueva, el comando `crear-primer-rh` registra a la primera persona de RH.

## calendario

Reúne en una consulta los descansos obligatorios, las fechas que registra RH y los cumpleaños.

| Método | Ruta | Requiere |
|---|---|---|
| GET | `/calendario/?desde=&hasta=` | Sesión |
| POST | `/calendario/` | `calendario.crear` |
| PATCH | `/calendario/{id_fecha}` | `calendario.editar` |
| DELETE | `/calendario/{id_fecha}` | `calendario.borrar` |

**Reglas**

- El rango máximo es de 366 días.
- Los descansos de la LFT (art. 74) y los cumpleaños **se calculan**: llegan con `id` nulo y no se editan. Los descansos por
  elecciones los registra RH, porque cambian por ley.
- Los cumpleaños son solo de empleados activos y no muestran el año de nacimiento. El del 29 de febrero pasa al 28 en años
  no bisiestos.
- RH registra dos tipos: `DESCANSO_OFICIAL`, que no cuenta como día de vacaciones, y `EVENTO_INTERNO`, que sí cuenta.

**Tabla `fechas_calendario`:** `titulo`, `fecha`, `tipo`, `descripcion` y las columnas del
[borrado lógico](arquitectura.md#borrado-lógico).

**Efecto en otros módulos:** agregar o quitar un `DESCANSO_OFICIAL` no recalcula solicitudes ya creadas.

## horarios

Define horarios reutilizables que cumplen la LFT, los asigna a las personas y muestra el de cada una. Vacaciones cuenta los días con ellos.
El avance está en su [plan](planes/horarios-desarrollo.md).

| Método | Ruta | Requiere |
|---|---|---|
| GET | `/horarios/` | Sesión |
| POST, PATCH | `/horarios/` y `/{id_horario}` | `horarios.administrar` |
| PUT | `/horarios/{id_horario}/dias/{desde}` | `horarios.administrar` |
| GET | `/horarios/revision?anio=` | `horarios.administrar`. Los que pasan del máximo semanal de ese año, con las personas del alcance |
| GET | `/horarios/semana?desde=&id_departamento=` | Alcance. Una fila por persona activa, con `limit` y `offset` |
| GET | `/horarios/empleados/{id_empleado}?desde=&hasta=` | Alcance. Hasta 62 días |
| GET | `/horarios/empleados/{id_empleado}/asignaciones` | Alcance |
| POST | `/horarios/asignaciones` | `horarios.asignar` y alcance. De 1 a 100 personas |
| PATCH, DELETE | `/horarios/asignaciones/{id_asignacion}` | `horarios.asignar` y alcance |
| PUT, DELETE | `/horarios/empleados/{id_empleado}/dias/{fecha}` | `horarios.asignar` y alcance |

**Horarios**

- `dia` va de 1 (lunes) a 7 (domingo); el que no aparece es de descanso. Las horas son locales (`HH:mm`) y, si la salida es menor que la
  entrada, el turno termina al día siguiente.
- Cada cambio de días crea una versión que rige desde su fecha hasta la siguiente. Solo se cambian desde hoy y hasta con cinco años de
  anticipación; repetir la fecha reemplaza esa versión. Al crear un horario, `desde` puede ser pasada.
- **Se rechaza (422):** más horas semanales que el máximo del año (48 en 2026, 46, 44, 42 y 40 desde 2030), más de 12 horas en un día,
  más de seis días seguidos, menos de 30 minutos de descanso y un turno que empieza antes de que termine el anterior. También se revisa la
  semana en que cambian los días.
- **Se avisa en `avisos`:** más de 8 horas diurnas, 7.5 mixtas o 7 nocturnas en un día, trabajo en domingo y semanas que pasarán del máximo
  del año siguiente.
- Un horario no se borra: se desactiva. El nombre es único, sin distinguir mayúsculas.
- Cambiar sus días aplica a todos los que lo tienen. Si alguno dejaría de cumplir la ley, no se guarda y el error lo nombra.
- Crear y editar se registran en `auditoria` como `horario.editar`.

**Consultas**

- Cada quien ve el suyo; RH, todos; gerentes y coordinadores, además, los de los departamentos a su cargo. Fuera del alcance responde 404.
- `origen` es `CAMBIO`, `TEMPORAL`, `FIJO` o `SIN_HORARIO`. Un día con origen y sin horas es de descanso.
- `descanso_oficial` y `ausencia` (`VACACIONES` o `PERMISO` aprobados) no quitan las horas del horario. El motivo del permiso no se muestra.
- La semana va de lunes a domingo e incluye la fecha pedida.
- Lo borrado no aparece ni cuenta. Se conserva en la base, pero ninguna ruta lo muestra.

**Asignaciones**

- Cada día rige el cambio de ese día; si no hay, la asignación temporal; si no, la última fija.
- Sin `hasta` es fija y rige hasta que empieza otra. Con `hasta` es temporal, y al terminar vuelve la fija. Dos temporales no se enciman, ni
  dos fijas empiezan el mismo día (409).
- El pasado no cambia: todo empieza hoy o después. Solo el primer horario de una persona puede empezar antes, desde su fecha de alta.
- Se asigna a todas las personas pedidas o a ninguna; el error indica cuáles no pueden y por qué. Deben estar activas, y el horario también.
- Cada cambio revisa la ley en los días que toca, junto con los que ya tenía la persona.
- RH alcanza a todos; los demás, a los departamentos a su cargo. Fuera del alcance responde 404.
- **Nadie cambia su propio horario (403)**, tampoco al editar los días de uno que tiene asignado.
- Borrar una asignación, quitar o reemplazar el cambio de un día y reemplazar los días de un horario son
  [borrados lógicos](arquitectura.md#borrado-lógico). Los dos `DELETE` piden `{"motivo"}`.
- `motivo` es obligatorio y `acuerdo`, opcional. En `auditoria` quedan como `horario.asignar` y `horario.cambiar_dia`, con el id de la persona.

## vacaciones

Lleva el saldo, las solicitudes de vacaciones y permisos, y su aprobación por niveles.

| Método | Ruta | Requiere |
|---|---|---|
| GET | `/vacaciones/saldo` | Alcance; el propio |
| GET | `/vacaciones/estimado?desde=&hasta=` | Alcance; el propio. Devuelve `{"dias"}` |
| GET | `/vacaciones/solicitudes` | Alcance; las propias, o todas con `vacaciones.ver_todas` |
| POST | `/vacaciones/solicitudes` | Alcance; con `id_motivo` es un permiso |
| GET | `/vacaciones/pendientes` | Alcance; lo que me toca aprobar |
| POST | `/vacaciones/solicitudes/{id_solicitud}/aprobar` | Tener el paso en turno |
| POST | `/vacaciones/solicitudes/{id_solicitud}/rechazar` | Tener el paso en turno; motivo obligatorio |
| POST | `/vacaciones/solicitudes/{id_solicitud}/cancelar` | Ver [estados](#estados) |
| POST | `/vacaciones/ajustes` | `vacaciones.ajustar_saldo` y el empleado en su alcance (si no, 404); nunca el propio |
| GET | `/vacaciones/motivos-permiso` | Alcance; los inactivos, con `vacaciones.administrar_motivos` |
| POST, PATCH | `/vacaciones/motivos-permiso` y `/{id_motivo}` | `vacaciones.administrar_motivos` |
| PUT | `/vacaciones/motivos-permiso/{id_motivo}/topes/{anio}` | `vacaciones.administrar_motivos` |

### Ruta de aprobación

| Solicita | Paso 1 | Paso 2 |
|---|---|---|
| Empleado | Coordinador | RH |
| Coordinador | Gerente | RH |
| Gerente | Gerencia General | RH |
| Gerencia General | RH | — |
| RH | Gerente de RH | — |
| Gerente de RH | Gerencia General | — |

- El **gerente de RH** es quien tiene rol `RH` y está a cargo del departamento de RH.
- Si falta un encargado, el paso sube: coordinador → gerente del departamento o del superior → Gerencia General. También sube
  si el encargado se va con la solicitud en curso.
- Si falta el gerente de RH, el paso pasa a Gerencia General.
- Nadie resuelve su propia solicitud.
- Cada paso guarda el **nivel** que aprueba, no la persona. Así la solicitud no se detiene si esa persona cambia de puesto, y
  un cambio de organización no altera el historial.

### Estados

```mermaid
stateDiagram-v2
    [*] --> PENDIENTE: solicitar (aparta días)
    PENDIENTE --> PENDIENTE: aprobar un paso intermedio
    PENDIENTE --> APROBADA: aprobar el último paso (descuenta días)
    PENDIENTE --> RECHAZADA: rechazar
    PENDIENTE --> CANCELADA: cancela el solicitante
    APROBADA --> CANCELADA: cancela otra persona con permiso (devuelve días)
```

Para cancelar una aprobada hace falta `vacaciones.cancelar_aprobadas` y que el solicitante esté en su alcance; si no, 403.

### Días y saldo

- Se cuentan los días que trabaja la persona según su [horario](#horarios), sin descansos oficiales. Una fecha sin horario se cuenta de
  **lunes a sábado**. Máximo 366 días naturales por solicitud.
- `/vacaciones/estimado` usa el mismo conteo, también para permisos. Devuelve 0 si no trabaja ninguno de esos días y no revisa el saldo, los
  topes ni si las fechas ya pasaron. El frontend debe mostrar este número en lugar de calcularlo.
- Cambiar un horario no recalcula las solicitudes ya creadas.
- Días por año de servicio cumplido, según la LFT: 12, 14, 16, 18 y 20 los primeros cinco; después, 2 más por cada cinco
  años. Durante el primer año el saldo es 0.
- **Disponible** = días de todos los años cumplidos + movimientos − días de vacaciones pendientes.
- Al aprobar, se descuentan primero los días del año más antiguo y se vuelve a revisar el saldo.
- No se solicitan vacaciones con inicio pasado ni fechas encimadas.
- El saldo no se edita: se calcula de `movimientos_vacaciones` (`DISFRUTE`, `CANCELACION` y `AJUSTE`).

### Permisos

Son solicitudes con motivo. Usan la misma ruta, estados y conteo, pero **no tocan el saldo** ni exigen antigüedad.

| Motivo inicial | Con goce | Tope |
|---|---|---|
| Enfermedad | Sí | 1 día por semestre |
| Fallecimiento de un familiar | Sí | 3 días por solicitud |
| Boda | Sí | 3 días por solicitud |
| Personal | No | Sin tope |

- Cada tope aplica desde su año hasta que se registre otro posterior. Ejemplo: para dar 4 días de enfermedad en 2027,
  `PUT .../topes/2027` con `{"periodo": "SEMESTRAL", "dias_por_periodo": 2}`. Los años pasados no se modifican.
- El periodo es `ANUAL` o `SEMESTRAL` (enero a junio y julio a diciembre). Lo no usado no se acumula.
- Cuenta la fecha del permiso, no el día en que se pide. Con tope por periodo, no puede cruzar dos periodos.
- Se registran hasta 30 días después. Un motivo no se borra, se desactiva, y no puede cambiar su goce de sueldo.

### Antes de usarlo con empleados reales

1. Asignar un rol a cada empleado, incluido al menos un `GERENCIA_GENERAL`. Sin él, las rutas que lo necesitan responden 422.
2. [Registrar las jefaturas](#pendiente-capturar-las-jefaturas-reales).
3. Completar `alta`, departamento y puesto. Gerencia General no necesita departamento.
4. Cargar en `/vacaciones/ajustes` los días ya tomados, en negativo. Sin esto, cada persona aparece con los días de todos sus
   años.

**Archivos clave:** `Domain/RutaDeAprobacion.cs`, `Domain/Saldo.cs`, `Domain/PeriodoSolicitado.cs`,
`Application/Solicitar.cs`, `Application/ResolverSolicitud.cs` y `Application/CancelarSolicitud.cs`.

**No incluye:** prima vacacional, vencimiento de días, notificaciones, permisos por horas, comprobantes, incapacidades del
IMSS, maternidad ni paternidad.

«Hoy» es la fecha de `America/Tijuana`.
