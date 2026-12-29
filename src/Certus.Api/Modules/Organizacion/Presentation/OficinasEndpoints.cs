using Certus.Api.Core;
using Certus.Api.Modules.Organizacion.Application;
using Certus.Api.Modules.Roles.Domain;
using Certus.Api.Modules.Roles.Presentation;
using Certus.Api.Shared;

namespace Certus.Api.Modules.Organizacion.Presentation;

public static class OficinasEndpoints
{
    public static void MapOficinas(this WebApplication app)
    {
        var oficinas = app.MapRecurso("/api/v1/oficinas", "Organización · Oficinas");

        oficinas.MapGet("/", (AdministrarOficinas administrar, CancellationToken cancelacion) => administrar.Listar(cancelacion))
            .WithSummary("Listar oficinas");

        oficinas.MapGet("/{id_oficina}", (string id_oficina, AdministrarOficinas administrar, CancellationToken cancelacion) =>
                administrar.Ver(Entrada.IdDeRuta("id_oficina", id_oficina), cancelacion))
            .WithSummary("Consultar una oficina")
            .ProducesErrores(404);

        oficinas.MapPost("/", async (
                HttpRequest peticion, AdministrarOficinas administrar, CancellationToken cancelacion) =>
            {
                var datos = await OrganizacionEntrada.LeerOficina(peticion, cancelacion);
                return Results.Json(await administrar.Crear(datos, cancelacion), statusCode: 201);
            })
            .RequierePermiso(Permiso.CatalogosCrear)
            .WithSummary("Crear una oficina")
            .DocumentaCuerpo<DatosOficina>()
            .Produces<OficinaDto>(201)
            .ProducesErrores(403);

        oficinas.MapPatch("/{id_oficina}", async (
                string id_oficina, HttpRequest peticion, AdministrarOficinas administrar, CancellationToken cancelacion) =>
            {
                var id = Entrada.IdDeRuta("id_oficina", id_oficina);
                var cambios = await OrganizacionEntrada.LeerOficina(peticion, cancelacion);
                return await administrar.Editar(id, cambios, cancelacion);
            })
            .RequierePermiso(Permiso.CatalogosEditar)
            .WithSummary("Editar una oficina")
            .DocumentaCuerpo<DatosOficina>()
            .ProducesErrores(403, 404);

        oficinas.MapDelete("/{id_oficina}", async (
                string id_oficina, AdministrarOficinas administrar, CancellationToken cancelacion) =>
            {
                await administrar.Borrar(Entrada.IdDeRuta("id_oficina", id_oficina), cancelacion);
                return Results.NoContent();
            })
            .RequierePermiso(Permiso.CatalogosBorrar)
            .WithSummary("Borrar una oficina, si nadie la usa")
            .Produces(204)
            .ProducesErrores(403, 404, 409);
    }
}
