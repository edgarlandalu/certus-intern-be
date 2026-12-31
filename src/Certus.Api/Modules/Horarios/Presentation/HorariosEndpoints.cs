using System.Security.Claims;
using Certus.Api.Core;
using Certus.Api.Modules.Auditoria.Domain;
using Certus.Api.Modules.Auditoria.Presentation;
using Certus.Api.Modules.Auth.Presentation;
using Certus.Api.Modules.Horarios.Application;
using Certus.Api.Modules.Horarios.Domain;
using Certus.Api.Modules.Horarios.Infrastructure;
using Certus.Api.Modules.Roles.Domain;
using Certus.Api.Modules.Roles.Presentation;
using Certus.Api.Shared;

namespace Certus.Api.Modules.Horarios.Presentation;

public static class HorariosEndpoints
{
    public static void AddHorarios(this IServiceCollection servicios)
    {
        servicios.AddScoped<IHorarios, RepositorioHorarios>();
        servicios.AddScoped<IAsignaciones, RepositorioAsignaciones>();
        servicios.AddScoped<IPersonal, Personal>();
        servicios.AddScoped<IDescansosOficiales, DescansosOficiales>();
        servicios.AddScoped<IAusencias, Ausencias>();
        servicios.AddScoped<AdministrarHorarios>();
        servicios.AddScoped<CambiarDiasDeHorario>();
        servicios.AddScoped<RevisarHorarios>();
        servicios.AddScoped<ConsultarHorarios>();
        servicios.AddScoped<PersonasACargo>();
        servicios.AddScoped<AvisosDePersona>();
        servicios.AddScoped<AsignarHorario>();
        servicios.AddScoped<CambiarDia>();
    }

    public static void MapHorarios(this WebApplication app)
    {
        var horarios = app.MapRecurso("/api/v1/horarios", "Horarios");
        MapCatalogo(horarios);
        horarios.MapConsultas();
        horarios.MapAsignaciones();
        horarios.MapCambiosDeDia();
    }

    private static void MapCatalogo(RouteGroupBuilder horarios)
    {
        horarios.MapGet("/", (AdministrarHorarios administrar, CancellationToken cancelacion) =>
                administrar.Listar(cancelacion))
            .WithSummary("Horarios con sus días, los anteriores y los programados");

        horarios.MapGet("/revision", (
                string? anio, ClaimsPrincipal usuario, RevisarHorarios revisar, CancellationToken cancelacion) =>
                revisar.Ejecutar(usuario.IdUsuario(), HorariosEntrada.LeerAnio(anio), cancelacion))
            .RequierePermiso(Permiso.HorariosAdministrar)
            .WithSummary("Horarios que pasan del máximo semanal de un año, y quién los tiene")
            .WithDescription("El máximo baja de 48 horas en 2026 a 40 en 2030. `empleados` trae solo a los de tu alcance.")
            .ProducesErrores(403);

        horarios.MapPost("/", async (
                HttpRequest peticion, AdministrarHorarios administrar, Auditar auditar, CancellationToken cancelacion) =>
            {
                var (nombre, dias) = await HorariosEntrada.LeerHorario(peticion, cancelacion);
                var horario = await administrar.Crear(nombre, dias, cancelacion);
                await auditar.Registrar(Accion.HorarioEditar, horario.Id, ["nombre", "desde", "dias"]);
                return Results.Json(horario, statusCode: 201);
            })
            .RequierePermiso(Permiso.HorariosAdministrar)
            .WithSummary("Crear un horario")
            .WithDescription("Rechaza lo que la ley prohíbe; lo que permite con condiciones llega en `avisos`.")
            .DocumentaCuerpo<CrearHorarioRequest>()
            .Produces<HorarioDto>(201)
            .ProducesErrores(403, 409);

        horarios.MapPatch("/{id_horario}", async (
                string id_horario,
                HttpRequest peticion,
                AdministrarHorarios administrar,
                Auditar auditar,
                CancellationToken cancelacion) =>
            {
                var id = Entrada.IdDeRuta("id_horario", id_horario);
                var (nombre, activo) = await HorariosEntrada.LeerCambios(peticion, cancelacion);
                var horario = await administrar.Editar(id, nombre, activo, cancelacion);
                string[] enviados = [.. nombre is null ? [] : new[] { "nombre" }, .. activo is null ? [] : new[] { "activo" }];
                await auditar.Registrar(Accion.HorarioEditar, id, enviados);
                return horario;
            })
            .RequierePermiso(Permiso.HorariosAdministrar)
            .WithSummary("Renombrar, activar o desactivar un horario")
            .WithDescription("Uno desactivado no se asigna, pero quien ya lo tiene lo conserva.")
            .DocumentaCuerpo<EditarHorarioRequest>()
            .ProducesErrores(403, 404, 409);

        horarios.MapPut("/{id_horario}/dias/{desde}", async (
                string id_horario,
                string desde,
                HttpRequest peticion,
                ClaimsPrincipal usuario,
                CambiarDiasDeHorario cambiar,
                Auditar auditar,
                CancellationToken cancelacion) =>
            {
                var (id, fecha) = HorariosEntrada.LeerRutaDeDias(id_horario, desde);
                var dias = await HorariosEntrada.LeerDias(fecha, peticion, cancelacion);
                var horario = await cambiar.Ejecutar(usuario.IdUsuario(), id, dias, cancelacion);
                await auditar.Registrar(Accion.HorarioEditar, id, ["dias"]);
                return horario;
            })
            .RequierePermiso(Permiso.HorariosAdministrar)
            .WithSummary("Cambiar los días y horas de un horario desde una fecha")
            .WithDescription(
                "Desde hoy o después. Aplica a todos los que lo tienen y conserva los días anteriores. Nadie cambia el "
                + "horario que él mismo tiene.")
            .DocumentaCuerpo<CambiarDiasRequest>()
            .ProducesErrores(403, 404);
    }
}
