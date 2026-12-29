using Certus.Api.Core;
using Certus.Api.Modules.Organizacion.Application;
using Certus.Api.Modules.Roles.Domain;
using Certus.Api.Modules.Roles.Presentation;
using Certus.Api.Shared;

namespace Certus.Api.Modules.Organizacion.Presentation;

public static class DepartamentosEndpoints
{
    public static void MapDepartamentos(this WebApplication app)
    {
        var departamentos = app.MapRecurso("/api/v1/departamentos", "Organización · Departamentos");

        departamentos.MapGet("/", (AdministrarDepartamentos administrar, CancellationToken cancelacion) => administrar.Listar(cancelacion))
            .WithSummary("Listar departamentos");

        departamentos.MapGet("/{id_departamento}", (string id_departamento, AdministrarDepartamentos administrar, CancellationToken cancelacion) =>
                administrar.Ver(Entrada.IdDeRuta("id_departamento", id_departamento), cancelacion))
            .WithSummary("Consultar un departamento")
            .ProducesErrores(404);

        departamentos.MapPost("/", async (
                HttpRequest peticion, AdministrarDepartamentos administrar, CancellationToken cancelacion) =>
            {
                var datos = await OrganizacionEntrada.LeerDepartamento(peticion, cancelacion);
                return Results.Json(await administrar.Crear(datos, cancelacion), statusCode: 201);
            })
            .RequierePermiso(Permiso.CatalogosCrear)
            .WithSummary("Crear un departamento")
            .DocumentaCuerpo<DatosDepartamento>()
            .Produces<DepartamentoDto>(201)
            .ProducesErrores(403, 409);

        departamentos.MapPatch("/{id_departamento}", async (
                string id_departamento, HttpRequest peticion, AdministrarDepartamentos administrar, CancellationToken cancelacion) =>
            {
                var id = Entrada.IdDeRuta("id_departamento", id_departamento);
                var cambios = await OrganizacionEntrada.LeerCambiosDepartamento(peticion, cancelacion);
                return await administrar.Editar(id, cambios, cancelacion);
            })
            .RequierePermiso(Permiso.CatalogosEditar)
            .WithSummary("Editar un departamento")
            .DocumentaCuerpo<EditarDepartamentoRequest>()
            .ProducesErrores(403, 404, 409);

        departamentos.MapDelete("/{id_departamento}", async (
                string id_departamento, AdministrarDepartamentos administrar, CancellationToken cancelacion) =>
            {
                await administrar.Borrar(Entrada.IdDeRuta("id_departamento", id_departamento), cancelacion);
                return Results.NoContent();
            })
            .RequierePermiso(Permiso.CatalogosBorrar)
            .WithSummary("Borrar un departamento, si nadie lo usa")
            .Produces(204)
            .ProducesErrores(403, 404, 409);
    }
}
