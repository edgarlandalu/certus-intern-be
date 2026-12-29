using Certus.Api.Core;
using Certus.Api.Modules.Calendario.Application;
using Certus.Api.Modules.Calendario.Domain;
using Certus.Api.Modules.Calendario.Infrastructure;
using Certus.Api.Modules.Roles.Domain;
using Certus.Api.Modules.Roles.Presentation;
using Certus.Api.Shared;

namespace Certus.Api.Modules.Calendario.Presentation;

public static class CalendarioEndpoints
{
    public static void AddCalendario(this IServiceCollection servicios)
    {
        servicios.AddScoped<IFechasCalendario, FechasCalendario>();
        servicios.AddScoped<IColaboradores, Colaboradores>();
        servicios.AddScoped<ConsultarCalendario>();
        servicios.AddScoped<CrearFecha>();
        servicios.AddScoped<EditarFecha>();
        servicios.AddScoped<BorrarFecha>();
    }

    public static void MapCalendario(this WebApplication app)
    {
        var calendario = app.MapGroup("/api/v1/calendario")
            .WithTags("calendario")
            .WithMetadata(
                new ProducesResponseTypeMetadata(401, typeof(RespuestaError), ["application/json"]),
                new ProducesResponseTypeMetadata(422, typeof(RespuestaEntradaInvalida), ["application/json"]));

        calendario.MapGet("/", async (
                string? desde, string? hasta, ConsultarCalendario consultar, CancellationToken cancelacion) =>
            {
                var entrada = Entrada.DeParametros();
                var inicio = entrada.ParametroFecha("desde", desde);
                var fin = entrada.ParametroFecha("hasta", hasta);
                entrada.Validar();
                return await consultar.Ejecutar(inicio, fin, cancelacion);
            })
            .WithSummary("Calendario visible para cualquier usuario autenticado")
            .WithDescription(
                "Descansos oficiales, eventos internos y cumpleaños de empleados activos entre `desde` y `hasta` "
                + "(AAAA-MM-DD, inclusive, máximo 366 días), ordenados por fecha.");

        calendario.MapPost("/", async (HttpRequest peticion, CrearFecha crear, CancellationToken cancelacion) =>
                Results.Json(
                    await crear.Ejecutar(await CalendarioEntrada.LeerDatos(peticion, cancelacion), cancelacion),
                    statusCode: StatusCodes.Status201Created))
            .RequierePermiso(Permiso.CalendarioCrear)
            .WithSummary("Agregar un descanso o evento (solo RH)")
            .DocumentaCuerpo<DatosFecha>()
            .Produces<FechaCalendarioDto>(StatusCodes.Status201Created)
            .Produces<RespuestaError>(StatusCodes.Status403Forbidden);

        calendario.MapPatch("/{id_fecha}", async (
                string id_fecha, HttpRequest peticion, EditarFecha editar, CancellationToken cancelacion) =>
            {
                var id = CalendarioEntrada.LeerId(id_fecha);
                return await editar.Ejecutar(id, await CalendarioEntrada.LeerCambios(peticion, cancelacion), cancelacion);
            })
            .RequierePermiso(Permiso.CalendarioEditar)
            .WithSummary("Editar una fecha agregada por RH (solo RH)")
            .DocumentaCuerpo<EditarFechaRequest>()
            .Produces<RespuestaError>(StatusCodes.Status403Forbidden)
            .Produces<RespuestaError>(StatusCodes.Status404NotFound);

        calendario.MapDelete("/{id_fecha}", async (
                string id_fecha, BorrarFecha borrar, CancellationToken cancelacion) =>
            {
                await borrar.Ejecutar(CalendarioEntrada.LeerId(id_fecha), cancelacion);
                return Results.NoContent();
            })
            .RequierePermiso(Permiso.CalendarioBorrar)
            .WithSummary("Borrar una fecha agregada por RH (solo RH)")
            .Produces(StatusCodes.Status204NoContent)
            .Produces<RespuestaError>(StatusCodes.Status403Forbidden)
            .Produces<RespuestaError>(StatusCodes.Status404NotFound);
    }
}
