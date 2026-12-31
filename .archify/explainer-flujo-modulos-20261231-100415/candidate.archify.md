# ¿Cómo fluye el trabajo entre los módulos de Certus? {#flujo-modulos}

Una petición con sesión pasa primero por `auth` y, según la ruta, por `roles`. Después la atiende **un solo módulo**, que pide datos a otros si los necesita. Las acciones sensibles terminan en `auditoria`.

- `auth` responde quién es la persona. Lo revisa en cada petición, sin caché.[](source:sesion)
- `roles` responde qué puede hacer y sobre quién.[](source:alcance)
- Las reglas de un módulo no conocen a los demás: declaran un puerto y un adaptador lo conecta.[](source:puertos)
- `vacaciones` es el que más depende de otros: usa `empleados`, `organizacion`, `roles` y `calendario`.[](source:adaptadores)

@answer scope="Backend en C# · revisión 1e4cb95 · 9 módulos"
@meta locale=es
@source sesion title="Validar la sesión" path=src/Certus.Api/Modules/Auth/Application/ValidarSesion.cs lines=5:28
@source permiso title="Exigir un permiso" path=src/Certus.Api/Modules/Roles/Application/ExigirPermiso.cs lines=13:33
@source alcance title="Resolver el alcance" path=src/Certus.Api/Modules/Roles/Application/ResolverAlcance.cs lines=15:33
@source editar title="Endpoint para editar un empleado" path=src/Certus.Api/Modules/Empleados/Presentation/EmpleadosEndpoints.cs lines=109:128
@source auditar title="Registrar una acción" path=src/Certus.Api/Modules/Auditoria/Application/RegistrarAccion.cs lines=10:27
@source puertos title="Puertos de vacaciones" path=src/Certus.Api/Modules/Vacaciones/Application/Puertos.cs lines=5:36
@source adaptadores title="Adaptadores de vacaciones" path=src/Certus.Api/Modules/Vacaciones/Infrastructure/Adaptadores.cs lines=14:98
@source organigrama title="Adaptador de roles hacia organizacion" path=src/Certus.Api/Modules/Roles/Infrastructure/Organigrama.cs lines=8:25
@source acceso title="Dar acceso a un empleado" path=src/Certus.Api/Modules/Auth/Application/DarAcceso.cs lines=26:61
@source asignar title="Asignar un rol" path=src/Certus.Api/Modules/Roles/Application/AdministrarRolDeEmpleado.cs lines=53:77
@source solicitar title="Solicitar vacaciones" path=src/Certus.Api/Modules/Vacaciones/Application/Solicitar.cs lines=18:49
@source resolver title="Aprobar o rechazar" path=src/Certus.Api/Modules/Vacaciones/Application/ResolverSolicitud.cs lines=15:69

## ¿Por qué módulos pasa una petición? {#peticion}

Ejemplo: alguien edita un expediente con `PATCH /empleados/{id}`.[](source:editar)

@sequence id=editar-expediente title="Editar un expediente"
| actor cliente | Frontend | frontend |
| actor auth | auth | security | source:sesion |
| actor roles | roles | security | source:alcance |
| actor empleados | empleados | backend | source:editar |
| actor auditoria | auditoria | database | source:auditar |
| phase | Comprobar el acceso |
| cliente | auth | Petición con token |
| auth | roles | Id del usuario | security |
| roles | empleados | Permiso concedido | security |
| phase | Aplicar el cambio |
| empleados | roles | ¿Sobre quién? |
| roles | empleados | Alcance | return |
| empleados | auditoria | empleado.editar | emphasis |
| empleados | cliente | Expediente actualizado | return |

@steps id=pasos-peticion
| p-auth | auth | Busca la sesión y confirma que la cuenta y el empleado siguen activos. Si no, responde 401. | editar-expediente | auth |
| p-roles | roles | Exige `empleados.editar`. Sin él, responde 403 antes de leer los datos. | editar-expediente | roles |
| p-empleados | empleados | Aplica el alcance y sus reglas, y guarda. Fuera del alcance responde 404. | editar-expediente | empleados |
| p-auditoria | auditoria | Guarda quién, cuándo, desde qué IP y qué campos envió, nunca sus valores. | editar-expediente | auditoria |

## ¿Qué le pide cada módulo a otro? {#dependencias}

La flecha va de quien pregunta a quien tiene el dato. Se omiten la sesión, el permiso y la auditoría, porque son comunes.

@architecture id=mapa-modulos title="Preguntas entre módulos"
| role backend | Módulo que atiende |
| role security | Decide el acceso |
| role database | Datos que otros consultan |
| vacaciones | vacaciones | backend | source:adaptadores |
| usuarios | usuarios | backend |
| calendario | calendario | backend |
| roles | roles | security | source:organigrama |
| auth | auth | security | source:acceso |
| organizacion | organizacion | database |
| empleados | empleados | database |
| vacaciones > calendario | descansos |
| vacaciones > roles | rol y alcance |
| vacaciones > organizacion | encargados |
| vacaciones > empleados | alta y área |
| usuarios > roles | último RH |
| calendario > empleados | cumpleaños |
| roles > organizacion | jefaturas |
| roles > auth | RH con acceso |
| auth > empleados | si está activo |
| organizacion > empleados | si existe |
| empleados > roles | alcance |

@callout level=note title="perfiles no aparece"
| No pregunta nada a otros módulos. Solo guarda referencias a un departamento, un puesto y una oficina de `organizacion`. |

## ¿Qué módulos intervienen en el alta de una persona? {#alta}

@workflow id=alta-persona title="Alta de una persona"
| role backend | Paso de RH |
| role security | Acceso |
| role external | La persona |
| expediente | Crear expediente | backend |
| rol | Asignar rol | security | source:asignar |
| dirige | ¿Dirige un área? | backend |
| jefatura | Registrar jefatura | backend |
| cuenta | Dar acceso | security | source:acceso |
| entra | Entra al sistema | external |
| expediente > rol | |
| rol > dirige | |
| dirige > jefatura | sí |
| dirige > cuenta | no |
| jefatura > cuenta | |
| cuenta > entra | | emphasis |

@steps id=pasos-alta
| a-expediente | Crear expediente | Módulo `empleados`. Necesita estatus `A` y un correo para poder dar acceso después. | alta-persona | expediente |
| a-rol | Asignar rol | Módulo `roles`. Sin rol, la persona entra pero recibe 403 en lo que depende de un permiso o del alcance. | alta-persona | rol |
| a-jefatura | Registrar jefatura | Módulo `organizacion`. La jefatura no asigna el rol: son dos pasos. | alta-persona | jefatura |
| a-cuenta | Dar acceso | Módulo `auth`. Crea la cuenta en `usuarios` con una contraseña temporal. | alta-persona | cuenta |

## ¿Qué módulos intervienen en unas vacaciones? {#vacaciones}

@workflow id=flujo-vacaciones title="Solicitud de vacaciones"
| role backend | Lo hace vacaciones |
| role security | Consulta roles y organizacion |
| role database | Consulta calendario |
| role external | Resultado |
| lane pedir | Solicitar |
| lane resolver | Resolver |
| dias | Contar los días | database | pedir | source:solicitar |
| ruta | Definir la ruta | security | pedir |
| saldo | Revisar el saldo | backend | pedir |
| pendiente | Queda pendiente | backend | pedir |
| turno | ¿Aprueba el encargado? | security | resolver | source:resolver |
| ultimo | ¿Es el último paso? | backend | resolver |
| aprobada | Aprobada | external | resolver |
| rechazada | Rechazada | external | resolver |
| dias > ruta | |
| ruta > saldo | |
| saldo > pendiente | |
| pendiente > turno | |
| turno > ultimo | sí |
| turno > rechazada | no |
| ultimo > aprobada | sí | emphasis |
| ultimo > pendiente | no | dashed |

@steps id=pasos-vacaciones
| v-dias | Contar los días | `calendario` da los descansos oficiales. Se cuenta de lunes a sábado. | flujo-vacaciones | dias |
| v-ruta | Definir la ruta | `organizacion` dice quién está a cargo y `roles`, con qué rol. Si falta alguien, el paso sube de nivel. | flujo-vacaciones | ruta |
| v-saldo | Revisar el saldo | Sin días suficientes o con fechas encimadas, responde 409. | flujo-vacaciones | saldo |
| v-turno | ¿Aprueba el encargado? | Se decide con los encargados de ese momento, no con los del día en que se pidió. | flujo-vacaciones | turno |
| v-ultimo | ¿Es el último paso? | Antes de aprobar se revisa otra vez el saldo y se descuentan los días. | flujo-vacaciones | ultimo |

@callout level=note title="Permisos y auditoría"
| Un permiso, como boda o enfermedad, sigue la misma ruta, pero usa el tope de su motivo en lugar del saldo. |
| Solicitar y resolver no se registran en `auditoria`: cada paso guarda quién lo resolvió y cuándo. Los ajustes de saldo sí se registran. |

## ¿Qué hace cada módulo? {#resumen}

| Módulo | Qué aporta al flujo |
| --- | --- |
| `auth` | Abre, valida y cierra sesiones; crea cuentas y cambia contraseñas |
| `roles` | Permisos, alcance y protección de la última persona de RH |
| `empleados` | Expediente: estatus, fecha de alta, departamento y puesto |
| `organizacion` | Departamentos, puestos, oficinas y jefaturas |
| `usuarios` | Correo de cada cuenta y su empleado |
| `perfiles` | Catálogo que agrupa departamento, puesto y oficina; no da permisos |
| `calendario` | Descansos, eventos y cumpleaños |
| `vacaciones` | Saldo, solicitudes, permisos y aprobaciones |
| `auditoria` | Rastro de las acciones sensibles |
