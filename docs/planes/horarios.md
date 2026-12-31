# Plan: módulo de horarios

> **Estado:** propuesta del 31 de diciembre de 2026. No hay código. Cambia el esquema y el contrato, así que necesita aprobación antes de
> empezar. Las tareas, los archivos y las pruebas están en [`horarios-desarrollo.md`](horarios-desarrollo.md).

**Objetivo:** que RH asigne a cada persona sus días de trabajo y sus horas. Un horario puede ser **fijo**, **temporal** o cambiar **un solo
día**, sin perder lo que estaba vigente antes.

Este plan traduce la ley a reglas del sistema; no sustituye la revisión de un abogado laboral. Lo marcado con ⚖️ debe confirmarse con uno.

## 1. Qué exige la ley

### Límites por año

La semana de 40 horas llega por etapas. Cada cambio aplica desde el 1 de enero.[^decreto]

| Año | Jornada ordinaria semanal | Horas extra pagadas al doble, por semana |
|---|---|---|
| 2026 | 48 h | 9 h |
| **2027** | **46 h** | 9 h |
| 2028 | 44 h | 10 h |
| 2029 | 42 h | 11 h |
| 2030 | 40 h | 12 h |

**Urgente, con o sin sistema:** una jornada de lunes a sábado de 8 horas suma 48 y excede el límite desde el 1 de enero de 2027. Reducirla no
permite bajar el sueldo ni las prestaciones.

### Reglas que afectan a un horario

| Regla | Artículo de la LFT | Qué hará el sistema |
|---|---|---|
| Diurna, de 6 a 20 h: 8 horas. Nocturna, de 20 a 6 h: 7. Mixta: 7.5 | 60 y 61 | Clasificar cada día y avisar si se pasa |
| Con 3.5 horas nocturnas o más, la mixta cuenta como nocturna | 60 | Calcularlo, no preguntarlo |
| La jornada puede distribuirse de común acuerdo | 58 | Permitir días desiguales y pedir la referencia del acuerdo |
| Ordinaria y extra nunca suman más de 12 horas al día | 68 | Rechazar |
| Descanso de al menos media hora en jornada continua | 63 | Rechazar si falta |
| Si no se puede salir en el descanso, cuenta como trabajo | 64 | Un campo del horario; cambia la suma de horas |
| Al menos un día de descanso por cada seis de trabajo | 69 | Rechazar siete días seguidos |
| Trabajar en domingo da una prima de al menos 25 % | 71 | Avisar; el pago es de nómina |
| Descansos obligatorios | 74 y 75 | Marcarlos con los datos de `calendario` |
| Menores de 16 años: 6 horas diarias. Menores de 18: sin horas extra | 177 y 5, fracción IV | Fuera del alcance, salvo que la empresa los contrate |

### Cambiar el horario de una persona

- La duración de la jornada va en el contrato (art. 25), y su distribución es **de común acuerdo** (art. 58).
- El patrón solo puede pedir al Tribunal que modifique las condiciones por causas económicas (art. 57).
- No encontré un plazo legal de aviso previo. ⚖️ Conviene que el contrato prevea horarios variables y fije uno.

Por eso cada cambio guarda motivo, autor y fecha, y la persona puede ver su horario.

### Registro electrónico de jornada

Es otra obligación y **este módulo no la cumple**. Un horario dice lo planeado; el registro, la hora real de entrada y salida.[^stps]

| Tamaño de la empresa | Obligatorio desde |
|---|---|
| 251 personas o más | **1 de mayo de 2027** |
| 51 a 250 | 1 de enero de 2029 |
| 11 a 50 | 1 de enero de 2030 |

- Los centros de trabajo de 1 a 10 personas están exceptuados. ⚖️ La excepción habla de centros de trabajo y el calendario, de tamaño de
  empresa.
- También se exceptúa al personal de confianza y a jefaturas con autonomía real sobre su tiempo. Sus límites de jornada siguen vigentes.
- La multa por no llevarlo va de 250 a 5,000 UMA (art. 994, fracción IV Bis).
- **Aplica a esta empresa**, que tiene 251 personas o más, aunque Certus todavía no se use. El módulo de **asistencia**, u otro sistema, debe
  estar listo antes del 1 de mayo. Necesita estos horarios para calcular retardos y horas extra.

## 2. Cómo funcionará

RH crea **horarios** reutilizables, como «Matutino L-V», y los asigna a cada persona. Un departamento puede tener varios. Para saber qué le toca a alguien un día, gana el primero que exista:

```mermaid
flowchart LR
  F[Persona y fecha] --> A{¿Cambio de ese día?}
  A -- Sí --> R[Horario del día]
  A -- No --> B{¿Asignación temporal vigente?}
  B -- Sí --> R
  B -- No --> C{¿Asignación fija?}
  C -- Sí --> R
  C -- No --> S[Sin horario]
```

| Caso | Cómo se registra |
|---|---|
| **Fijo:** «siempre de 8 a 16» | Asignación sin fecha final. Sigue hasta que otra fija la reemplace |
| **Temporal:** «dos semanas en la tarde» | Asignación con fecha final. Al terminar vuelve sola a la fija |
| **Un día:** «el viernes entra a las 10» o «descansa» | Cambio de ese día |
| **Actualizar el horario de todo un grupo** | Nuevos días y horas del mismo horario, desde una fecha. Los anteriores se conservan |

El pasado no se modifica: todo cambio aplica desde hoy o después. La única excepción es el primer horario de una persona, que puede empezar
desde su fecha de alta.

### Tablas nuevas

| Tabla | Guarda |
|---|---|
| `horarios` | `nombre` (único) y `activo` |
| `horario_dias` | `id_horario`, `desde`, `dia_semana`, `entrada`, `salida`, `minutos_descanso` y `descanso_cuenta`. Un día sin fila es de descanso |
| `asignaciones_horario` | `id_empleado`, `id_horario`, `desde`, `hasta` (vacío si es fijo), `motivo`, `acuerdo`, `id_autor` y `creada_en` |
| `cambios_horario` | `id_empleado`, `fecha`, horas o descanso, `motivo`, `id_autor` y `creado_en`. Uno por persona y día |

- Las horas son locales, sin zona. Si la salida es menor que la entrada, el turno termina al día siguiente.
- `desde` en `horario_dias` sigue el patrón de `topes_permiso`: rige hasta que otro posterior lo reemplace.
- Los límites por año van en el código, en un solo lugar: el decreto ya fijó todos hasta 2030.

### Endpoints

| Método | Ruta | Requiere |
|---|---|---|
| GET | `/horarios/` | Sesión |
| POST, PATCH | `/horarios/` y `/{id_horario}` | `horarios.administrar` |
| PUT | `/horarios/{id_horario}/dias/{desde}` | `horarios.administrar` |
| GET | `/horarios/revision?anio=` | `horarios.administrar`. Horarios que excederán el límite de ese año |
| GET | `/horarios/empleados/{id_empleado}?desde=&hasta=` | Alcance. Su horario, día por día |
| GET | `/horarios/semana?desde=&id_departamento=` | Alcance. La semana de un equipo |
| POST | `/horarios/asignaciones` | `horarios.asignar` y alcance. Una o varias personas |
| PATCH, DELETE | `/horarios/asignaciones/{id}` | `horarios.asignar` y alcance. Mueve el final de una temporal, o borra una que aún no empieza |
| PUT, DELETE | `/horarios/empleados/{id_empleado}/dias/{fecha}` | `horarios.asignar` y alcance |

- RH tiene los dos permisos de inicio. Puede dar `horarios.asignar` a gerentes y coordinadores, que solo cambian a su equipo.
- Nadie cambia su propio horario (403). Fuera del alcance responde 404.
- Los roles ya editados no reciben permisos nuevos: RH debe marcarlos.
- Cada cambio se registra en `auditoria`: `horario.editar`, `horario.asignar` y `horario.cambiar_dia`.

### Rechazar o avisar

| Rechaza (422) | Guarda y avisa |
|---|---|
| Más horas ordinarias por semana que las del año | Más de 8, 7 o 7.5 horas en un día ⚖️ |
| Más de 12 horas en un día | Trabajo en domingo |
| Siete días seguidos de trabajo | Trabajo en un descanso obligatorio |
| Jornada continua sin media hora de descanso | El horario excederá el límite del año siguiente |

Se revisa la semana completa que resulta de sumar asignaciones y cambios, no cada registro por separado. Dos asignaciones temporales encimadas
responden 409.

## 3. Decisiones

**Tomadas el 31 de diciembre de 2026**

| Pregunta | Respuesta |
|---|---|
| ¿Cuántas personas trabajan en la empresa? | 251 o más. El sistema aún no se usa |
| ¿Quién asigna horarios? | RH, y los jefes a quienes RH dé el permiso |
| ¿A quién se asignan? | A cada persona; varían por departamento y por persona |
| ¿Hay turnos nocturnos? | No se conoce ninguno, pero el sistema los admite |
| ¿Cómo se cuentan las vacaciones? | Con el horario de cada persona. A quien trabaja de lunes a viernes, una semana le cuesta 5 días y no 6 |

**Por confirmar**

- [ ] ⚖️ ¿Se permiten más de 8 horas en un día para descansar otro? Propuesta: sí, con aviso y la referencia del acuerdo.
- [ ] ⚖️ ¿El descanso cuenta como tiempo trabajado? Propuesta: definirlo en cada horario, según si la persona puede salir.
- [ ] Horarios reales de cada departamento, y quién trabaja hoy más de 46 horas.

## 4. Lo que no incluye

Entradas y salidas reales, retardos, cálculo de horas extra, pagos, intercambio de turnos entre compañeros, generación automática de turnos y
notificaciones.

## 5. Fuentes

Consultadas el 31 de diciembre de 2026:

- [Ley Federal del Trabajo](https://www.diputados.gob.mx/LeyesBiblio/pdf/LFT.pdf), última reforma del 14 de mayo de 2026.
- [Decreto de reducción de la jornada](https://www.diputados.gob.mx/LeyesBiblio/ref/lft/LFT_ref52_01may26.pdf), DOF del 1 de mayo de 2026.
- [Disposiciones del registro electrónico](https://dof.gob.mx/nota_detalle.php?codigo=5807804&fecha=16/12/2026), DOF del 16 de diciembre de
  2026.

[^decreto]: Decreto del 1 de mayo de 2026, transitorios segundo, cuarto y séptimo.
[^stps]: LFT, artículo 132, fracción XXXIV, y disposiciones cuarta, quinta y segundo transitorio de la STPS.
