using Certus.Api.Core;
using Certus.Api.Modules.Roles.Domain;
using Certus.Api.Modules.Roles.Presentation;
using Certus.Api.Modules.Vacaciones.Application;
using Certus.Api.Shared;

namespace Certus.Api.Modules.Vacaciones.Presentation;

public static class MotivosEndpoints
{
    public static void MapMotivos(this RouteGroupBuilder vacaciones)
    {
        var motivos = vacaciones.MapGroup("/motivos-permiso");

        motivos.MapGet("", async (
                Solicitante solicitante, ConsultarMotivos consultar, CancellationToken cancelacion) =>
                await consultar.Ejecutar(await solicitante.Obtener(cancelacion), cancelacion))
            .WithSummary("Motivos de permiso y mis días disponibles (RH ve también los inactivos)")
            .ProducesErrores(403);

        motivos.MapPost("", async (
                HttpRequest peticion, AdministrarMotivos administrar, CancellationToken cancelacion) =>
            {
                var (nombre, conGoce) = await VacacionesEntrada.LeerMotivo(peticion, cancelacion);
                return Results.Json(await administrar.Crear(nombre, conGoce, cancelacion), statusCode: 201);
            })
            .RequierePermiso(Permiso.VacacionesAdministrarMotivos)
            .WithSummary("Agregar un motivo de permiso (solo RH)")
            .WithDescription("Se crea sin tope de días; agrégalo con `PUT .../topes/{anio}`.")
            .DocumentaCuerpo<CrearMotivoRequest>()
            .Produces<MotivoDto>(201)
            .ProducesErrores(403, 409);

        motivos.MapPatch("/{id_motivo}", async (
                string id_motivo, HttpRequest peticion, AdministrarMotivos administrar, CancellationToken cancelacion) =>
            {
                var id = Entrada.IdDeRuta("id_motivo", id_motivo);
                var (nombre, activo) = await VacacionesEntrada.LeerCambiosDeMotivo(peticion, cancelacion);
                return await administrar.Editar(id, nombre, activo, cancelacion);
            })
            .RequierePermiso(Permiso.VacacionesAdministrarMotivos)
            .WithSummary("Renombrar, activar o desactivar un motivo (solo RH)")
            .DocumentaCuerpo<EditarMotivoRequest>()
            .ProducesErrores(403, 404, 409);

        motivos.MapPut("/{id_motivo}/topes/{anio}", async (
                string id_motivo,
                string anio,
                HttpRequest peticion,
                AdministrarMotivos administrar,
                CancellationToken cancelacion) =>
            {
                var (id, desdeAnio) = VacacionesEntrada.LeerRutaDeTope(id_motivo, anio);
                var tope = await VacacionesEntrada.LeerTope(desdeAnio, peticion, cancelacion);
                return await administrar.GuardarTope(id, tope, cancelacion);
            })
            .RequierePermiso(Permiso.VacacionesAdministrarMotivos)
            .WithSummary("Definir los días de un motivo a partir de un año (solo RH)")
            .WithDescription(
                "Crea o reemplaza el tope de ese año, vigente hasta que haya otro posterior. No cambia las solicitudes "
                + "existentes ni admite años pasados.")
            .DocumentaCuerpo<GuardarTopeRequest>()
            .ProducesErrores(403, 404);
    }
}
