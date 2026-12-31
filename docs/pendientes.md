# Pendientes y limitaciones

Lo que falta y lo que conviene saber antes de tocar el proyecto, al 31 de diciembre de 2026. Al terminar algo, márcalo aquí.

## Por hacer

- [ ] **Fusionar la migración.** `main` llega hasta `perfiles`. `feat/cierre` ya contiene las demás ramas `feat/*`.
- [ ] **Probar desde el frontend.** Estas acciones pasan las pruebas de contrato, pero falta comprobarlas en pantalla:
  - [ ] `calendario`: crear, editar y borrar una fecha.
  - [ ] `organizacion`: las escrituras, salvo el alta de departamentos, y el 409 al borrar un registro en uso.
  - [ ] `perfiles`, `empleados`, `usuarios` y `roles`: completos.
  - [ ] `auth`: dar acceso y el bloqueo por intentos.
  - [ ] `vacaciones`: aprobación final, rechazar, cancelar y los motivos.
- [ ] **Módulo de horarios.** Tareas 1 a 7 terminadas en la API; faltan el frontend, que debe usar `/vacaciones/estimado` antes de asignar horarios, y el cierre: [plan](planes/horarios-desarrollo.md).
- [ ] **Registro electrónico de jornada.** Obligatorio para la empresa desde el 1 de mayo de 2027. Falta decidir si se construye o se contrata.

## Decisiones por tomar

- [ ] **Quién mantendrá el sistema y dónde se desplegará.**
- [ ] **Quién autoriza volver atrás** si falla un despliegue.
- [ ] **Contraseña temporal.** `debe_cambiar_password` es solo un aviso: con la contraseña que definió RH se puede usar toda la API. El
  frontend obliga a cambiarla; falta decidir si también la API.
- [ ] **Auditoría en la misma transacción.** Hoy se guarda después de la acción: si el proceso cae en medio, falta ese registro. Hay que
  cambiarlo si la ley exige un rastro completo.
- [ ] **Permiso `usuarios.crear`.** Ningún endpoint lo exige y el frontend ya lo retiró. Falta decidir si se quita de la API, que cambia
  el contrato.
- [ ] **Revisión legal de los cumpleaños**, visibles para cualquiera con sesión.

## Para salir a producción

Los pasos y comandos están en [`despliegue.md`](despliegue.md).

- [ ] Servidor, licencia de SQL Server, dominio y certificados.
- [ ] Cambiar las contraseñas expuestas en el historial de git del backend anterior.
- [ ] Proxy con HTTPS y límite de accesos por IP, y `PROXIES_CONFIABLES`. Sin ella, la auditoría guarda la IP del proxy.
- [ ] Cuentas `certus_migra` y `certus_app`, sin usar `sa`.
- [ ] Si se adopta una base existente, buscar antes registros huérfanos.
- [ ] Cargar empleados, roles y saldos reales, validados por RH: [qué necesita vacaciones](modulos.md#antes-de-usarlo-con-empleados-reales).
- [ ] [Capturar las jefaturas reales](modulos.md#pendiente-capturar-las-jefaturas-reales).
- [ ] Comprobar que no exista ninguna cuenta `@prueba.certus.mx`.
- [ ] Respaldos automáticos, una restauración de prueba y alertas, con una persona responsable.
- [ ] Ensayo en un servidor igual al de producción. Hasta ahora solo se hizo en contenedores locales.
- [ ] Apertura gradual, empezando con RH y un departamento.

## Fuera de este repositorio

- [ ] **`test:contrato` del frontend** todavía levanta el backend de Python. Hay que apuntarlo a esta API.
- [ ] **Documentos del frontend.** Su `README.md` aún dice que esta API reenvía a FastAPI, y su `docs/modulos.md`, cómo usar FastAPI directo.

## Limitaciones conocidas

- **Intentos por IP:** la API limita por correo; por IP, solo el proxy.
- **Inactividad:** la sesión no se cierra sola; dura 8 horas.
- **Listados:** sin `limit`, empleados, usuarios y solicitudes devuelven todo.
- **Descansos oficiales:** agregar o quitar uno no recalcula las solicitudes ya creadas.
- **Permisos nuevos:** un rol ya editado no los recibe solo, tampoco RH.
- **Auditoría:** no tiene endpoint; se consulta en la tabla. Tampoco hay un borrado de registros antiguos.
- **Correos:** no se revisa la dirección de escritura en dominios árabes o hebreos.
- **Volver a Python:** ya no es posible, desde la migración `Horarios`.
- **Vacaciones no incluye** prima vacacional, vencimiento de días, notificaciones, permisos por horas, comprobantes ni incapacidades. La
  lista completa está en [`modulos.md`](modulos.md#vacaciones).
