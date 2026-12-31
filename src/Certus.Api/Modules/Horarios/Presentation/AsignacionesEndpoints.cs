using System.Security.Claims;
using Certus.Api.Core;
using Certus.Api.Modules.Auditoria.Domain;
using Certus.Api.Modules.Auditoria.Presentation;
using Certus.Api.Modules.Auth.Presentation;
using Certus.Api.Modules.Horarios.Application;
using Certus.Api.Modules.Roles.Domain;
using Certus.Api.Modules.Roles.Presentation;
using Certus.Api.Shared;

namespace Certus.Api.Modules.Horarios.Presentation;

/// <summary>La auditoría registra a la persona cuyo horario cambia, no el id de la asignación.</summary>
public static class AsignacionesEndpoints
{
    public static void MapAsignaciones(this RouteGroupBuilder horarios)
    {
        var asignaciones = horarios.MapGroup("/asignaciones");

        asignaciones.MapPost("", async (
                HttpRequest peticion,
                ClaimsPrincipal usuario,
                AsignarHorario asignar,
                Auditar auditar,
                CancellationToken cancelacion) =>
            {
                var (pedida, enviados) = await AsignacionesEntrada.LeerAsignacion(peticion, cancelacion);
                var creadas = await asignar.Ejecutar(usuario.IdUsuario(), pedida, cancelacion);
                foreach (var asignacion in creadas)
                {
                    await auditar.Registrar(Accion.HorarioAsignar, asignacion.IdEmpleado, enviados);
                }

                return Results.Json(creadas, statusCode: 201);
            })
            .RequierePermiso(Permiso.HorariosAsignar)
            .WithSummary("Asignar un horario a una o varias personas de tu alcance")
            .WithDescription(
                "Se asigna a todas o a ninguna. Sin `hasta` es fijo; con `hasta`, temporal, y al terminar vuelve el fijo. "
                + "Empieza hoy o después; solo el primer horario de una persona puede empezar desde su fecha de alta.")
            .DocumentaCuerpo<AsignarHorarioRequest>()
            .Produces<IReadOnlyList<AsignacionDto>>(201)
            .ProducesErrores(403, 404, 409);

        asignaciones.MapPatch("/{id_asignacion}", async (
                string id_asignacion,
                HttpRequest peticion,
                ClaimsPrincipal usuario,
                AsignarHorario asignar,
                Auditar auditar,
                CancellationToken cancelacion) =>
            {
                var id = Entrada.IdDeRuta("id_asignacion", id_asignacion);
                var hasta = await AsignacionesEntrada.LeerFinal(peticion, cancelacion);
                var asignacion = await asignar.MoverFinal(usuario.IdUsuario(), id, hasta, cancelacion);
                await auditar.Registrar(Accion.HorarioAsignar, asignacion.IdEmpleado, ["hasta"]);
                return asignacion;
            })
            .RequierePermiso(Permiso.HorariosAsignar)
            .WithSummary("Mover el final de una asignación temporal")
            .DocumentaCuerpo<MoverFinalRequest>()
            .ProducesErrores(403, 404, 409);

        asignaciones.MapDelete("/{id_asignacion}", async (
                string id_asignacion,
                HttpRequest peticion,
                ClaimsPrincipal usuario,
                AsignarHorario asignar,
                Auditar auditar,
                CancellationToken cancelacion) =>
            {
                var id = Entrada.IdDeRuta("id_asignacion", id_asignacion);
                var motivo = await AsignacionesEntrada.LeerMotivoDeBorrado(peticion, cancelacion);
                var idEmpleado = await asignar.Borrar(usuario.IdUsuario(), id, motivo, cancelacion);
                await auditar.Registrar(Accion.HorarioAsignar, idEmpleado, ["motivo"]);
                return Results.NoContent();
            })
            .RequierePermiso(Permiso.HorariosAsignar)
            .WithSummary("Borrar una asignación que empieza hoy o después")
            .DocumentaCuerpo<BorrarRequest>()
            .Produces(204)
            .ProducesErrores(403, 404);
    }

    public static void MapCambiosDeDia(this RouteGroupBuilder horarios)
    {
        var dia = horarios.MapGroup("/empleados/{id_empleado}/dias/{fecha}");

        dia.MapPut("", async (
                string id_empleado,
                string fecha,
                HttpRequest peticion,
                ClaimsPrincipal usuario,
                CambiarDia cambiar,
                Auditar auditar,
                CancellationToken cancelacion) =>
            {
                var (id, dia) = AsignacionesEntrada.LeerRutaDeDia(id_empleado, fecha);
                var (cambio, motivo, enviados) = await AsignacionesEntrada.LeerCambio(dia, peticion, cancelacion);
                var guardado = await cambiar.Guardar(usuario.IdUsuario(), id, cambio, motivo, cancelacion);
                await auditar.Registrar(Accion.HorarioCambiarDia, id, enviados);
                return guardado;
            })
            .RequierePermiso(Permiso.HorariosAsignar)
            .WithSummary("Cambiar un solo día de una persona de tu alcance")
            .WithDescription("Desde hoy o después. Reemplaza el cambio que ya tuviera ese día.")
            .DocumentaCuerpo<CambiarDiaRequest>()
            .ProducesErrores(403, 404);

        dia.MapDelete("", async (
                string id_empleado,
                string fecha,
                HttpRequest peticion,
                ClaimsPrincipal usuario,
                CambiarDia cambiar,
                Auditar auditar,
                CancellationToken cancelacion) =>
            {
                var (id, dia) = AsignacionesEntrada.LeerRutaDeDia(id_empleado, fecha);
                var motivo = await AsignacionesEntrada.LeerMotivoDeBorrado(peticion, cancelacion);
                await cambiar.Quitar(usuario.IdUsuario(), id, dia, motivo, cancelacion);
                await auditar.Registrar(Accion.HorarioCambiarDia, id, ["motivo"]);
                return Results.NoContent();
            })
            .RequierePermiso(Permiso.HorariosAsignar)
            .WithSummary("Quitar el cambio de un día")
            .DocumentaCuerpo<BorrarRequest>()
            .Produces(204)
            .ProducesErrores(403, 404);
    }
}
