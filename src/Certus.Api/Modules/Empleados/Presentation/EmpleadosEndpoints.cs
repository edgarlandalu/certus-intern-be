using System.Security.Claims;
using Certus.Api.Core;
using Certus.Api.Modules.Auditoria.Domain;
using Certus.Api.Modules.Auditoria.Presentation;
using Certus.Api.Modules.Auth.Presentation;
using Certus.Api.Modules.Empleados.Application;
using Certus.Api.Modules.Empleados.Domain;
using Certus.Api.Modules.Empleados.Infrastructure;
using Certus.Api.Modules.Roles.Domain;
using Certus.Api.Modules.Roles.Presentation;
using Certus.Api.Shared;

namespace Certus.Api.Modules.Empleados.Presentation;

/// <summary>El alcance del usuario actual. Se pide antes de leer los datos: sin rol se responde 403, no 422.</summary>
public sealed class AlcanceActual(IAlcances alcances, IHttpContextAccessor http)
{
    public Task<AlcanceEmpleados> Obtener(CancellationToken cancelacion) =>
        alcances.DeUsuario(http.HttpContext!.User.IdUsuario(), cancelacion);
}

public static class EmpleadosEndpoints
{
    public static void AddEmpleados(this IServiceCollection servicios)
    {
        servicios.AddScoped<IEmpleados, RepositorioEmpleados>();
        servicios.AddScoped<IAlcances, Alcances>();
        servicios.AddScoped<IProteccionDeRh, ProteccionDeRh>();
        servicios.AddScoped<ConsultarEmpleados>();
        servicios.AddScoped<AdministrarEmpleados>();
        servicios.AddScoped<AlcanceActual>();
    }

    public static void MapEmpleados(this WebApplication app)
    {
        var empleados = app.MapRecurso("/api/v1/empleados", "Empleados");

        empleados.MapGet("/", async (
                string? limit,
                string? offset,
                string? buscar,
                string? estatus,
                string? id_departamento,
                HttpResponse respuesta,
                ConsultarEmpleados consultar,
                AlcanceActual alcanceActual,
                Auditar auditar,
                CancellationToken cancelacion) =>
            {
                var alcance = await alcanceActual.Obtener(cancelacion);
                var (filtro, pagina) = EmpleadosEntrada.LeerFiltro(limit, offset, buscar, estatus, id_departamento);
                var (registros, total) = await consultar.Listar(alcance, filtro, pagina, cancelacion);
                if (registros.Any(e => !alcance.EsPropio(e.Id)))
                {
                    await auditar.Registrar(Accion.EmpleadoListar);
                }

                respuesta.Headers[Cors.Total] = total.ToString();
                return registros;
            })
            .WithSummary("Empleados visibles según el rol")
            .WithDescription(
                "RH ve todos; Gerente y Coordinador, los de los departamentos a su cargo y a sí mismos; los demás, solo "
                + "su propia información. Los datos personales de otros y los de SAP llegan en null si no eres RH. "
                + "`buscar` toma palabras del nombre completo o del código, sin distinguir acentos. `limit` va de 1 a "
                + "100. `X-Total-Count` trae el total de todas las páginas.")
            .ProducesErrores(403);

        empleados.MapGet("/{id_empleado}", async (
                string id_empleado,
                ConsultarEmpleados consultar,
                AlcanceActual alcanceActual,
                Auditar auditar,
                CancellationToken cancelacion) =>
            {
                var alcance = await alcanceActual.Obtener(cancelacion);
                var id = Entrada.IdDeRuta("id_empleado", id_empleado);
                var empleado = await consultar.Ver(id, alcance, cancelacion);
                if (!alcance.EsPropio(id))
                {
                    await auditar.Registrar(Accion.EmpleadoConsultar, id);
                }

                return empleado;
            })
            .WithSummary("Empleado, si está dentro del alcance del rol")
            .ProducesErrores(403, 404);

        empleados.MapPost("/", async (
                HttpRequest peticion,
                AdministrarEmpleados administrar,
                AlcanceActual alcanceActual,
                Auditar auditar,
                TimeProvider reloj,
                CancellationToken cancelacion) =>
            {
                var alcance = await alcanceActual.Obtener(cancelacion);
                var (datos, enviados) = await EmpleadosEntrada.LeerAlta(peticion, Hoy(reloj), cancelacion);
                var empleado = await administrar.Crear(datos, alcance, cancelacion);
                await auditar.Registrar(Accion.EmpleadoCrear, empleado.Id, enviados);
                return Results.Json(empleado, statusCode: 201);
            })
            .RequierePermiso(Permiso.EmpleadosCrear)
            .WithSummary("Crear un empleado")
            .DocumentaCuerpo<EmpleadoRequest>()
            .Produces<EmpleadoDto>(201)
            .ProducesErrores(403, 409);

        empleados.MapPatch("/{id_empleado}", async (
                string id_empleado,
                HttpRequest peticion,
                AdministrarEmpleados administrar,
                AlcanceActual alcanceActual,
                Auditar auditar,
                TimeProvider reloj,
                CancellationToken cancelacion) =>
            {
                var alcance = await alcanceActual.Obtener(cancelacion);
                var id = Entrada.IdDeRuta("id_empleado", id_empleado);
                var (cambios, enviados) = await EmpleadosEntrada.LeerCambios(peticion, Hoy(reloj), cancelacion);
                var empleado = await administrar.Editar(id, cambios, alcance, cancelacion);
                await auditar.Registrar(Accion.EmpleadoEditar, id, enviados);
                return empleado;
            })
            .RequierePermiso(Permiso.EmpleadosEditar)
            .WithSummary("Editar un empleado")
            .DocumentaCuerpo<EmpleadoRequest>()
            .ProducesErrores(403, 404, 409);

        empleados.MapDelete("/{id_empleado}", async (
                string id_empleado,
                AdministrarEmpleados administrar,
                AlcanceActual alcanceActual,
                Auditar auditar,
                CancellationToken cancelacion) =>
            {
                var alcance = await alcanceActual.Obtener(cancelacion);
                var id = Entrada.IdDeRuta("id_empleado", id_empleado);
                await administrar.Borrar(id, alcance, cancelacion);
                await auditar.Registrar(Accion.EmpleadoBorrar, id);
                return Results.NoContent();
            })
            .RequierePermiso(Permiso.EmpleadosBorrar)
            .WithSummary("Borrar un empleado sin historial, con su cuenta")
            .Produces(204)
            .ProducesErrores(403, 404, 409);
    }

    // En UTC, como lo compara Python en su contenedor.
    private static DateOnly Hoy(TimeProvider reloj) => DateOnly.FromDateTime(reloj.GetUtcNow().UtcDateTime);
}
