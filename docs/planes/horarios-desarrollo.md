# Plan de desarrollo: módulo de horarios

Cómo construir lo que propone [`horarios.md`](horarios.md), que explica la ley y el diseño. Las tareas van en orden y cada una termina con
sus pruebas en verde.

## Antes de empezar

- [x] Aprobar las tablas, los endpoints y los dos permisos nuevos. Aprobado el 31 de diciembre de 2026.
- [x] Fusionar `feat/cierre` a `main` y crear la rama `feat/horarios`.
- [x] **Aceptar que se cierra la vuelta a Python.** Solo es posible mientras `Inicial` sea la única migración, y este módulo agrega otra. Como
  el sistema aún no se usa, el costo es bajo.

## Decisiones ya tomadas

| Tema | Decisión |
|---|---|
| Tamaño | 251 personas o más |
| Quién asigna | RH; puede dar el permiso a jefes, solo sobre su equipo |
| A quién se asigna | A la persona. El departamento sirve para elegir a varias a la vez; en uno puede haber varios horarios |
| Turnos nocturnos | Se admiten, también si terminan al día siguiente, aunque hoy no se conoce ninguno |
| Turnos rotativos | No existen hoy. Se cubren con asignaciones temporales |
| Vacaciones | Se cuentan con el horario de cada persona; sin horario, de lunes a sábado |

## Mapa de archivos

```
src/Certus.Api/Modules/Horarios/
  Domain/
    Jornada.cs                 horas de un día: duración y si es diurna, mixta o nocturna
    LimitesDeJornada.cs        máximos por año y revisión de una semana
    Horario.cs                 horario con sus días, vigentes desde una fecha
    Asignacion.cs              asignación fija o temporal, y cambio de un día
    HorarioVigente.cs          qué le toca a una persona en una fecha
    Repositorios.cs            IHorarios e IAsignaciones
    ExcepcionesHorarios.cs
  Application/
    Puertos.cs                 IPersonal (empleados y alcance) y IDiasLibres (descansos y vacaciones)
    AdministrarHorarios.cs     crear, renombrar, desactivar, cambiar días y revisar por año
    AsignarHorario.cs          fijo y temporal, a una o varias personas
    CambiarDia.cs              un solo día
    ConsultarHorarios.cs       por persona y por equipo
  Infrastructure/              repositorios, tablas de EF y adaptadores
  Presentation/                HorariosEndpoints.cs, AsignacionesEndpoints.cs y HorariosEntrada.cs
tests/Certus.Tests/Modulos/HorariosTests.cs
tests/Certus.Tests/Contrato/HorariosContrato.cs
```

**Archivos existentes que cambian**

| Archivo | Cambio |
|---|---|
| `Program.cs` | `AddHorarios` y `MapHorarios` |
| `Core/Errores.cs` | Las excepciones nuevas |
| `Shared/Entrada.cs` | Leer una hora (`HH:mm`) y una lista de objetos o de ids; hoy no puede |
| `Modules/Roles/Domain/Permiso.cs` | `horarios.administrar` y `horarios.asignar` |
| `Modules/Auditoria/Domain/RegistroAuditoria.cs` | Tres acciones |
| `Modules/Empleados/Infrastructure/RepositorioEmpleados.cs` | `TieneHistorial` incluye las asignaciones y los cambios |
| `Modules/Vacaciones/` (tarea 7) | Contar los días con el horario |
| `Comandos/SembrarPrueba.cs` | Dos horarios ficticios |

Las tareas 3 y 7 tocan módulos ajenos. Aprobar este plan incluye esos cambios.

## Tareas

### Tarea 1. Horas de un día

**Archivos:** `Domain/Jornada.cs` y `HorariosTests.cs`.

- [x] `Jornada(entrada, salida, minutosDescanso, descansoCuenta)`. Si la salida es menor que la entrada, termina al día siguiente; si son
  iguales, se rechaza.
- [x] Horas trabajadas: de entrada a salida, menos el descanso cuando no cuenta como trabajo.
- [x] Tipo: minutos entre las 20 y las 6. Ninguno es diurna; menos de 3.5 horas, mixta; 3.5 o más, nocturna.
- [x] Rechazar un descanso menor de 30 minutos y más de 12 horas trabajadas.

| Prueba | Esperado |
|---|---|
| 8:00 a 16:30, descanso de 30 min que no cuenta | 8 h, diurna |
| 14:00 a 22:00, con el mismo descanso | 7.5 h, mixta |
| 16:00 a 23:29 y 16:00 a 23:30 | Mixta y nocturna |
| 22:00 a 5:30, con el mismo descanso | 7 h, nocturna, termina al día siguiente |

### Tarea 2. Semana y vigencia

**Archivos:** `Domain/LimitesDeJornada.cs`, `Horario.cs`, `Asignacion.cs`, `HorarioVigente.cs` y sus pruebas.

- [x] Máximo semanal por año: 48, 46, 44, 42 y 40 horas; desde 2030, siempre 40.
- [x] Una semana va de lunes a domingo. Si cruza de año, se aplica el máximo menor.
- [x] Rechazar más horas que el máximo, más de seis días seguidos y un turno que empieza antes de que termine el del día anterior.
- [x] Avisar si un día pasa de 8, 7 o 7.5 horas, si se trabaja en domingo o en un descanso oficial y si se excederá el máximo del año
  siguiente.
- [x] Vigencia: cambio del día, luego temporal, luego la fija con el `desde` más reciente. Los días del horario son los de su último `desde`.

| Prueba | Esperado |
|---|---|
| Seis días de 8 h en 2026 y en 2027 | Válido y rechazado |
| Semana del 28 de diciembre de 2026 con 48 h | Rechazada: aplica el máximo de 2027 |
| Temporal del 1 al 15 sobre una fija | El 15 rige la temporal; el 16, la fija |
| Cambio a descanso dentro de una temporal | Descansa solo ese día |
| Días nuevos desde el 1 de marzo | El 28 de febrero conserva los anteriores |
| Seis días seguidos al final de una semana y uno al inicio de la otra | Rechazado |

### Tarea 3. Tablas y permisos

- [x] Configurar las cuatro tablas en `Infrastructure` y generar la migración:

  ```powershell
  docker compose run --rm sdk sh -c "dotnet tool restore && dotnet ef migrations add Horarios --project src/Certus.Api -o Shared/Migraciones"
  ```
- [x] Índices únicos: nombre del horario; horario, `desde` y día; persona y `desde` de las fijas; persona y fecha de los cambios.
- [x] Permisos y acciones de auditoría nuevos. RH recibe los dos permisos; ninguno es fijo.
- [x] Ampliar `TieneHistorial`.
- [x] Revisar el SQL de la migración y probarla en una base vacía y en la de desarrollo.

**Lista cuando:** `migrar` funciona en las dos y pasan `Las_migraciones_incluyen_todo_el_modelo` y las pruebas de contrato que ya existen.

### Tarea 4. Horarios

- [x] `Entrada` lee horas y listas de objetos, y reúne todos los errores con su posición, como `["body", "dias", 2, "entrada"]`.
- [x] Crear, renombrar, desactivar y listar.
- [x] `PUT /horarios/{id}/dias/{desde}` cambia los días desde hoy o después. Bloquea el horario antes de leerlo.
- [x] `GET /horarios/revision?anio=` lista los horarios que excederán el máximo de ese año. Las personas se agregan en la tarea 5.

```json
POST /api/v1/horarios/
{
  "nombre": "Matutino L-V",
  "desde": "2027-02-01",
  "dias": [
    { "dia": 1, "entrada": "08:00", "salida": "16:30", "minutos_descanso": 30, "descanso_cuenta": false }
  ]
}
```

`dia` va de 1 (lunes) a 7 (domingo). La respuesta trae `versiones`, cada una con `desde`, `dias`, `horas_semana` y `avisos`, una lista
de textos.

**Pruebas de contrato:** 401, 403 sin permiso, 409 por nombre repetido, 422 por más de 46 horas y por una hora mal escrita, y que los días
anteriores se conserven.

### Tarea 5. Asignaciones y cambios

- [x] `POST /horarios/asignaciones` recibe de 1 a 100 personas. Se guardan todas o ninguna; el error indica cuáles fallan.
- [x] Sin `hasta`, es fija; con `hasta`, temporal. Dos temporales encimadas responden 409.
- [x] `desde` es hoy o después. El primer horario de una persona puede empezar desde su fecha de alta.
- [x] Mover el final de una temporal y borrar una asignación que aún no empieza.
- [x] Cambiar un día o quitar ese cambio.
- [x] Orden de los bloqueos: el horario y después los empleados, por id. Con el bloqueo se revisa la semana completa.
- [x] Un horario desactivado no se asigna, pero quien ya lo tiene lo conserva.
- [x] `GET /horarios/revision` agrega a las personas con cada horario.
- [x] Al cambiar los días de un horario, revisar también a quienes ya lo tienen: sus temporales y cambios de un día pueden hacer que la semana
  pase del máximo.
- [x] Nadie edita los días de un horario que tiene asignado: lo hace otra persona. Decidido el 31 de diciembre de 2026.

```json
POST /api/v1/horarios/asignaciones
{
  "id_horario": "…",
  "empleados": ["…", "…"],
  "desde": "2027-02-01",
  "hasta": null,
  "motivo": "Apertura de sucursal",
  "acuerdo": "Contrato, cláusula 5"
}
```

**Pruebas de contrato:**

- [x] RH asigna a cualquiera menos a sí mismo (403).
- [x] Un coordinador con el permiso asigna a su equipo; fuera de él responde 404, y sin el permiso, 403.
- [x] La temporal termina y vuelve la fija.
- [x] Dos cambios simultáneos a la misma persona no pasan juntos el máximo semanal.
- [x] `auditoria` guarda los nombres de los campos, no sus valores.
- [x] Una persona con horario, o que lo asignó, no se borra (409).

### Tarea 6. Consultas

- [x] `GET /horarios/empleados/{id}?desde=&hasta=`: hasta 62 días, uno por fecha, con horas, origen (`FIJO`, `TEMPORAL`, `CAMBIO` o
  `SIN_HORARIO`) y si es descanso oficial, vacaciones o permiso aprobados.
- [x] `GET /horarios/semana?desde=&id_departamento=`: con `limit`, `offset` y `X-Total-Count`, y el alcance aplicado en SQL.
- [x] Listar las asignaciones de una persona con su id: sin él, la pantalla no puede mover ni borrar una.
- [x] El número de consultas no crece con el número de personas.
- [x] Cada persona ve el suyo; un empleado que pide el de otro recibe 404.
- [x] Lo borrado (`estatus` 0) no aparece ni cuenta en ninguna consulta.

### Tarea 7. Vacaciones

- [x] Nuevo puerto en `Vacaciones/Application/Puertos.cs`: qué días trabaja una persona entre dos fechas, o vacío si no tiene horario.
- [x] `PeriodoSolicitado.ContarLaborables` usa esos días y descarta los descansos oficiales. Una fecha sin horario se cuenta de lunes a
  sábado.
- [x] Las solicitudes ya creadas conservan sus días, como al agregar un descanso oficial.
- [x] Pruebas: de lunes a viernes, una semana cuesta 5; sin horario, 6; con descanso oficial, uno menos.
- [x] `GET /vacaciones/estimado?desde=&hasta=` devuelve los mismos días que se descuentan.

### Tarea 8. Frontend (`certus-intern-fe`)

Se trabaja en su propio repositorio y con sus reglas.

- [ ] Módulo `src/modules/horarios/` con repositorio HTTP y en memoria.
- [ ] Permisos nuevos en `permiso.ts` y en su sección de `permisos.ts`.
- [ ] **Horarios:** lista y formulario de siete días, con la suma semanal y los avisos a la vista.
- [ ] **Semana del equipo:** una fila por persona y una columna por día. Seleccionar personas, asignar, o tocar un día para cambiarlo.
- [ ] **Mi horario:** la semana de quien inició sesión.
- [ ] Confirmar antes de guardar si hay avisos legales.
- [ ] **Antes de asignar horarios reales:** `use-estimado-dias.ts` debe usar `GET /vacaciones/estimado`. Hoy cuenta de lunes a sábado y
  mostraría otro número. También cambia el texto de `solicitar-dialog.tsx`.

### Tarea 9. Cierre

- [ ] Horarios ficticios en `sembrar-prueba`.
- [ ] Actualizar `modulos.md`, `arquitectura.md`, `flujos.md` y `pendientes.md`.
- [ ] Recorrer las secciones 6 y 7 de `AGENTS.md` e indicar dónde se cumple cada punto.
- [ ] RH carga los horarios reales, corre la revisión de 2027 y 2028 y prueba una semana con un departamento.

## Cómo comprobar cada tarea

```powershell
docker compose run --rm sdk dotnet test                  # compila y corre las pruebas rápidas
docker compose --profile contrato build                  # desde la tarea 3
docker compose run --rm contrato
```

## Orden y fecha límite

```mermaid
flowchart LR
  T1[1 y 2. Reglas] --> T3[3. Tablas] --> T4[4. Horarios] --> T5[5. Asignaciones] --> T6[6. Consultas]
  T6 --> T7[7. Vacaciones] --> T9[9. Cierre]
  T6 --> T8[8. Frontend] --> T9
  T6 --> A[Asistencia]
```

**El registro electrónico no puede esperar a que se use Certus.** La obligación es de la empresa y empieza el **1 de mayo de 2027**, exista o no
este sistema. Asistencia necesita las tareas 1 a 6, así que conviene:

- [ ] Empezar ya la parte que no depende del código: marca y conexión de los relojes checadores, contratos, aviso de privacidad y
  capacitación.
- [ ] Decidir pronto si asistencia se construye aquí o se contrata a un proveedor mientras tanto.
- [ ] Si el tiempo no alcanza, dejar la tarea 7 para después: no la exige la ley.

## Riesgos

| Riesgo | Cómo se reduce |
|---|---|
| La ley se interpreta distinto en jornadas de más de 8 horas | Es un aviso y no un rechazo; legal lo confirma antes de cargar datos |
| Una regla rechaza un horario que hoy existe | Reunir los horarios reales antes de la tarea 4 y pasarlos por las reglas de las tareas 1 y 2 |
| Cambiar los días de un horario afecta a muchas personas | Solo aplica desde hoy, conserva lo anterior y la pantalla muestra a cuántas afecta |
| Los datos de una persona no tienen departamento o fecha de alta | RH los completa antes: sin departamento, solo RH puede asignarle horario |
