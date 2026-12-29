using Certus.Api.Core;
using Certus.Api.Modules.Organizacion.Application;
using Certus.Api.Modules.Roles.Domain;
using Certus.Api.Modules.Roles.Presentation;
using Certus.Api.Shared;

namespace Certus.Api.Modules.Organizacion.Presentation;

public static class PuestosEndpoints
{
    public static void MapPuestos(this WebApplication app)
    {
        var puestos = app.MapRecurso("/api/v1/puestos", "Organización · Puestos");

        puestos.MapGet("/", (AdministrarPuestos administrar, CancellationToken cancelacion) => administrar.Listar(cancelacion))
            .WithSummary("Listar puestos");

        puestos.MapGet("/{id_puesto}", (string id_puesto, AdministrarPuestos administrar, CancellationToken cancelacion) =>
                administrar.Ver(Entrada.IdDeRuta("id_puesto", id_puesto), cancelacion))
            .WithSummary("Consultar un puesto")
            .ProducesErrores(404);

        puestos.MapPost("/", async (
                HttpRequest peticion, AdministrarPuestos administrar, CancellationToken cancelacion) =>
            {
                var datos = await OrganizacionEntrada.LeerPuesto(peticion, cancelacion);
                return Results.Json(await administrar.Crear(datos, cancelacion), statusCode: 201);
            })
            .RequierePermiso(Permiso.CatalogosCrear)
            .WithSummary("Crear un puesto")
            .DocumentaCuerpo<DatosPuesto>()
            .Produces<PuestoDto>(201)
            .ProducesErrores(403, 409);

        puestos.MapPatch("/{id_puesto}", async (
                string id_puesto, HttpRequest peticion, AdministrarPuestos administrar, CancellationToken cancelacion) =>
            {
                var id = Entrada.IdDeRuta("id_puesto", id_puesto);
                var cambios = await OrganizacionEntrada.LeerCambiosPuesto(peticion, cancelacion);
                return await administrar.Editar(id, cambios, cancelacion);
            })
            .RequierePermiso(Permiso.CatalogosEditar)
            .WithSummary("Editar un puesto")
            .DocumentaCuerpo<EditarPuestoRequest>()
            .ProducesErrores(403, 404, 409);

        puestos.MapDelete("/{id_puesto}", async (
                string id_puesto, AdministrarPuestos administrar, CancellationToken cancelacion) =>
            {
                await administrar.Borrar(Entrada.IdDeRuta("id_puesto", id_puesto), cancelacion);
                return Results.NoContent();
            })
            .RequierePermiso(Permiso.CatalogosBorrar)
            .WithSummary("Borrar un puesto, si nadie lo usa")
            .Produces(204)
            .ProducesErrores(403, 404, 409);
    }
}
