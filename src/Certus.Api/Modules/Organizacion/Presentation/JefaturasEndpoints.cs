using Certus.Api.Core;
using Certus.Api.Modules.Auditoria.Domain;
using Certus.Api.Modules.Auditoria.Presentation;
using Certus.Api.Modules.Organizacion.Application;
using Certus.Api.Modules.Roles.Domain;
using Certus.Api.Modules.Roles.Presentation;
using Certus.Api.Shared;

namespace Certus.Api.Modules.Organizacion.Presentation;

public static class JefaturasEndpoints
{
    public static void MapJefaturas(this WebApplication app)
    {
        var jefaturas = app.MapRecurso("/api/v1/departamentos-jefes", "Organización · Jefes de departamento");

        jefaturas.MapGet("/", (AdministrarJefaturas administrar, CancellationToken cancelacion) =>
                administrar.Listar(cancelacion))
            .WithSummary("Listar jefaturas, incluidas las dadas de baja");

        jefaturas.MapPost("/", async (
                HttpRequest peticion, AdministrarJefaturas administrar, Auditar auditar, CancellationToken cancelacion) =>
            {
                var datos = await OrganizacionEntrada.LeerJefatura(peticion, cancelacion);
                var jefatura = await administrar.Crear(datos, cancelacion);
                await auditar.Registrar(Accion.JefaturaCrear, jefatura.Id);
                return Results.Json(jefatura, statusCode: 201);
            })
            .RequierePermiso(Permiso.JefesCrear)
            .WithSummary("Registrar al jefe de un departamento (solo RH)")
            .DocumentaCuerpo<DatosJefatura>()
            .Produces<JefaturaDto>(201)
            .ProducesErrores(403, 404, 409);

        jefaturas.MapDelete("/{id_jefe}", async (
                string id_jefe, AdministrarJefaturas administrar, Auditar auditar, CancellationToken cancelacion) =>
            {
                var id = Entrada.IdDeRuta("id_jefe", id_jefe);
                await administrar.DarDeBaja(id, cancelacion);
                await auditar.Registrar(Accion.JefaturaBaja, id);
                return Results.NoContent();
            })
            .RequierePermiso(Permiso.JefesDarDeBaja)
            .WithSummary("Dar de baja una jefatura (solo RH)")
            .WithDescription("Cambia el estatus a B; la fila se conserva como historial.")
            .Produces(204)
            .ProducesErrores(403, 404);
    }
}
