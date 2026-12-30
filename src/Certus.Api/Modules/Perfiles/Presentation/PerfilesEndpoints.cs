using Certus.Api.Core;
using Certus.Api.Modules.Perfiles.Application;
using Certus.Api.Modules.Perfiles.Domain;
using Certus.Api.Modules.Perfiles.Infrastructure;
using Certus.Api.Modules.Roles.Domain;
using Certus.Api.Modules.Roles.Presentation;
using Certus.Api.Shared;

namespace Certus.Api.Modules.Perfiles.Presentation;

public static class PerfilesEndpoints
{
    public static void AddPerfiles(this IServiceCollection servicios)
    {
        servicios.AddScoped<IRepositorio<Perfil>, RepositorioPerfiles>();
        servicios.AddScoped<AdministrarPerfiles>();
    }

    public static void MapPerfiles(this WebApplication app)
    {
        var perfiles = app.MapRecurso("/api/v1/perfiles", "Perfiles");

        perfiles.MapGet("/", (AdministrarPerfiles administrar, CancellationToken cancelacion) => administrar.Listar(cancelacion))
            .WithSummary("Listar perfiles");

        perfiles.MapGet("/{perfil_id}", (string perfil_id, AdministrarPerfiles administrar, CancellationToken cancelacion) =>
                administrar.Ver(Entrada.IdDeRuta("perfil_id", perfil_id), cancelacion))
            .WithSummary("Consultar un perfil")
            .ProducesErrores(404);

        perfiles.MapPost("/", async (
                HttpRequest peticion, AdministrarPerfiles administrar, CancellationToken cancelacion) =>
            {
                var datos = await PerfilesEntrada.LeerPerfil(peticion, cancelacion);
                return Results.Json(await administrar.Crear(datos, cancelacion), statusCode: 201);
            })
            .RequierePermiso(Permiso.CatalogosCrear)
            .WithSummary("Crear un perfil")
            .DocumentaCuerpo<DatosPerfil>()
            .Produces<PerfilDto>(201)
            .ProducesErrores(403, 409);

        perfiles.MapPatch("/{perfil_id}", async (
                string perfil_id, HttpRequest peticion, AdministrarPerfiles administrar, CancellationToken cancelacion) =>
            {
                var id = Entrada.IdDeRuta("perfil_id", perfil_id);
                var cambios = await PerfilesEntrada.LeerCambiosPerfil(peticion, cancelacion);
                return await administrar.Editar(id, cambios, cancelacion);
            })
            .RequierePermiso(Permiso.CatalogosEditar)
            .WithSummary("Editar un perfil")
            .DocumentaCuerpo<EditarPerfilRequest>()
            .ProducesErrores(403, 404, 409);

        perfiles.MapDelete("/{perfil_id}", async (
                string perfil_id, AdministrarPerfiles administrar, CancellationToken cancelacion) =>
            {
                await administrar.Borrar(Entrada.IdDeRuta("perfil_id", perfil_id), cancelacion);
                return Results.NoContent();
            })
            .RequierePermiso(Permiso.CatalogosBorrar)
            .WithSummary("Borrar un perfil, si nadie lo usa")
            .Produces(204)
            .ProducesErrores(403, 404, 409);
    }
}
