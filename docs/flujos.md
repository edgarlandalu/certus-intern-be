# Flujos del backend

Qué pasa dentro de la API: recibir una petición, iniciar sesión, comprobar permisos, guardar cambios y resolver vacaciones. La
organización del código está en [`arquitectura.md`](arquitectura.md); las reglas completas, en [`modulos.md`](modulos.md).

## Arranque

1. `Configuracion` lee las variables. Si falta una obligatoria o es insegura, el proceso termina con un error.
2. Se registran los servicios de cada módulo.
3. Si se pidió un comando (`migrar`, `crear-primer-rh` o `sembrar-prueba`), se ejecuta y el proceso termina.
4. Si no, se montan el middleware y las rutas, y la API empieza a atender.

## Una petición

```mermaid
flowchart TD
  A[Petición] --> B[Tomar la IP real, solo si viene de un proxy confiable]
  B --> C{¿Existen la ruta y el método?}
  C -- No --> E1[404 o 405]
  C -- Sí --> D{¿Ruta pública?}
  D -- Sí --> H
  D -- No --> F{¿Sesión válida?}
  F -- No --> E2[401]
  F -- Sí --> G{¿Tiene el permiso, si la ruta lo exige?}
  G -- No --> E3[403]
  G -- Sí --> H[Leer y validar la entrada]
  H -- Inválida --> E4[422 con todos los errores]
  H -- Válida --> I[Caso de uso: reglas, alcance y base de datos]
  I -- Regla incumplida --> E5[403, 404, 409 o 422]
  I -- Correcto --> J[Auditar, si es una acción sensible]
  J --> K[Respuesta en JSON]
```

- **El permiso va antes que los datos:** sin permiso responde 403 aunque el cuerpo sea inválido.
- **Log:** una línea por petición con método, ruta, código y duración, sin los parámetros de la URL.
- **Errores:** los casos de uso lanzan excepciones de dominio y `Core/Errores.cs` las traduce. Una no prevista responde 500 sin
  detalles; el detalle queda en el log.

| Código | Cuándo |
|---|---|
| 401 | Sin sesión, vencida o de alguien sin acceso; credenciales incorrectas |
| 403 | Sin rol, sin permiso o cambio reservado a otra persona |
| 404 | No existe, o no se revela que existe |
| 409 | Duplicado, en uso, sin saldo o ya resuelto por otra persona |
| 413 | Cuerpo de más de 1 MB |
| 422 | Entrada inválida o faltan datos para la operación |
| 429 | Demasiados intentos de entrar |

## Iniciar sesión

```mermaid
sequenceDiagram
  participant C as Cliente
  participant A as Entrar
  participant B as Base de datos
  C->>A: Correo y contraseña
  A->>B: Contar el intento
  alt Ya hubo 5 intentos
    A-->>C: 429 (15 minutos)
  end
  A->>B: Buscar la cuenta
  A->>A: Verificar el hash, también si la cuenta no existe
  alt Contraseña incorrecta o cuenta sin acceso
    A->>B: Auditar acceso.fallido
    A-->>C: 401, siempre con el mismo mensaje
  end
  A->>B: Transacción: confirmar que el hash no cambió y crear la sesión
  A->>B: Olvidar los intentos y borrar sesiones vencidas
  A->>B: Auditar acceso.entrar
  A-->>C: Token, vencimiento y debe_cambiar_password
```

- **El intento se cuenta antes del hash**, que es costoso a propósito: así tampoco sirven muchas peticiones simultáneas.
- **Hash antiguo:** se recalcula al entrar, sin que la persona lo note.
- **Contraseña restablecida al mismo tiempo:** la sesión no se abre con la anterior.
- El token viaja una sola vez; en la base queda su SHA-256.

**En cada petición** se busca la sesión y se revisa que no haya vencido y que la cuenta y el empleado sigan activos. Si algo falla, la
sesión se borra y responde 401.

**Contraseñas:** cambiar la propia cierra las demás sesiones. Si la restablece RH, se cierran todas y se quita el bloqueo por intentos.

## Permiso y alcance

Son dos preguntas distintas, y una operación puede exigir las dos:

| Pregunta | La responde | De dónde sale |
|---|---|---|
| ¿Puede hacer esto? | `ExigirPermiso` | Permisos vigentes de su rol |
| ¿Sobre quién? | `ResolverAlcance` | Rol base y jefaturas vigentes |

```mermaid
flowchart LR
  U[Usuario] --> E[Empleado] --> R[Rol y rol base]
  R --> P[Permisos]
  R --> B{Rol base}
  B -- RH --> T[Todos los empleados]
  B -- GERENTE --> G[Sus departamentos y los que les responden]
  B -- COORDINADOR --> C[Sus departamentos]
  B -- Otro --> S[Solo él mismo]
```

El alcance se aplica en la consulta o en el caso de uso. En `empleados`, alguien fuera del alcance responde 404. No hay caché: un cambio
de rol, permisos o jefatura vale desde la siguiente petición.

## Guardar cambios

1. **Validar** lo que no depende de otros cambios, antes de abrir la transacción.
2. **Abrir la transacción** con `ITransacciones`, si la operación tiene varios pasos.
3. **Bloquear** con `Bloquear` antes de leer lo que se protege.
4. **Volver a leer y comprobar** la regla ya con el bloqueo.
5. **Guardar.** Los índices únicos y las llaves foráneas son la última defensa: su error se traduce a una excepción de dominio.
6. **Auditar**, después de confirmar la transacción.

| Operación | Qué bloquea, en orden | Qué evita |
|---|---|---|
| Solicitar, cancelar, ajustar el saldo y aprobar el último paso de unas vacaciones | El empleado que las pide | Gastar dos veces los mismos días o encimar fechas |
| Asignar un rol distinto de RH | Las filas de roles con base RH → el rol → el empleado | Quedarse sin RH o asignar un rol recién dado de baja |
| Asignar un rol con base RH | El rol → el empleado | Dos asignaciones a la vez |
| Quitar un rol, inactivar o borrar a un empleado y borrar una cuenta | Las filas de roles con base RH | Que las dos últimas personas de RH pierdan el acceso a la vez |
| Editar o dar de baja un rol | El rol | Que dos cambios se pisen |
| Cambiar los días de un horario | El horario y luego las personas que lo tienen, por id | Que alguien quede fuera de la ley por dos cambios a la vez |
| Asignar un horario | El horario y luego las personas y quien asigna, por id | Lo mismo, y que dos asignaciones cruzadas se esperen entre sí |
| Cambiar un día | La persona y quien lo cambia, por id | Lo mismo |

Respeta el orden de la tabla: si dos operaciones bloquean en orden distinto, pueden esperarse entre sí.

Dos personas que resuelven a la vez el mismo paso no necesitan bloqueo: el cambio solo se guarda si sigue pendiente, y la segunda recibe
409.

## Alta de una persona

```mermaid
flowchart LR
  A["Crear el expediente<br/>POST /empleados/"] --> B["Asignar el rol<br/>PUT /roles/empleados/{id}"]
  B --> C["Dar acceso<br/>POST /empleados/{id}/acceso"]
  C --> D[Entra y cambia su contraseña]
  A -.->|si dirige un departamento| J["Registrar la jefatura<br/>POST /departamentos-jefes/"]
```

- El acceso exige un empleado con estatus `A` y un correo.
- Sin rol puede iniciar sesión, pero lo que depende del alcance o de un permiso responde 403.
- La jefatura no asigna el rol: son dos pasos.
- **Baja:** estatus `I` en el expediente. Corta las sesiones abiertas y conserva el historial.

## Vacaciones y permisos

Los estados y la ruta por rol están en [`modulos.md`](modulos.md#vacaciones). Así se procesa cada operación:

```mermaid
flowchart TD
  S[Solicitar] --> V[Validar fechas y contar días de lunes a sábado, sin descansos]
  V --> R[Definir la ruta según el rol y los encargados vigentes]
  R --> L[Bloquear al empleado]
  L --> O{¿Fechas encimadas?}
  O -- Sí --> X[409]
  O -- No --> M{¿Es permiso?}
  M -- Sí --> T{¿Cabe en el tope del motivo?}
  M -- No --> D{¿Alcanza el saldo?}
  T -- No --> X
  D -- No --> X
  T -- Sí --> P[Guardar PENDIENTE con sus pasos]
  D -- Sí --> P
  P --> Q{¿Le toca el paso en turno?}
  Q -- No --> Y[403]
  Q -- Rechaza --> Z[RECHAZADA]
  Q -- Aprueba, faltan pasos --> P
  Q -- Aprueba el último --> W[Revisar otra vez el saldo y descontar, solo en vacaciones]
  W --> F[APROBADA]
```

- **Los días pendientes se apartan**, sin escribir un movimiento: el saldo disponible ya los resta.
- **Quién aprueba se decide al resolver**, con los encargados de ese momento. Cada paso guarda el nivel, no la persona.
- **Al aprobar el último paso** se crean movimientos `DISFRUTE`, empezando por el año más antiguo.
- **Al cancelar una aprobada** se crean movimientos `CANCELACION` que devuelven esos mismos días.
- **Ajustar el saldo** agrega un movimiento `AJUSTE`; no edita los anteriores.

## Migrar y desplegar

`migrar` crea o actualiza el esquema y termina. Es un paso previo y con su propia cuenta; la API no puede cambiar tablas. Si la base la
creó Alembic y no se ha adoptado, se niega a continuar. Los comandos, las comprobaciones y la reversión están en
[`despliegue.md`](despliegue.md).
