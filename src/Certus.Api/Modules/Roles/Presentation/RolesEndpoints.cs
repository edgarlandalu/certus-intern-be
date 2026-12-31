using System.Security.Claims;
using Certus.Api.Core;
using Certus.Api.Modules.Auditoria.Domain;
using Certus.Api.Modules.Auditoria.Presentation;
using Certus.Api.Modules.Auth.Presentation;
using Certus.Api.Modules.Roles.Application;
using Certus.Api.Modules.Roles.Domain;
using Certus.Api.Modules.Roles.Infrastructure;
using Certus.Api.Shared;

namespace Certus.Api.Modules.Roles.Presentation;

/// <summary>El empleado y el rol de quien hace la petición.</summary>
public sealed class RolActual(IRoles roles, IHttpContextAccessor http)
{
    public Task<RolAsignado> Obtener(CancellationToken cancelacion) =>
        roles.ExigirRol(http.HttpContext!.User.IdUsuario(), cancelacion);
}

public static class RolesEndpoints
{
    public static void AddRoles(this IServiceCollection servicios)
    {
        servicios.AddScoped<ICatalogoRoles, CatalogoRoles>();
        servicios.AddScoped<IRolesDeEmpleados, RolesDeEmpleados>();
        servicios.AddScoped<AdministrarRoles>();
        servicios.AddScoped<AdministrarRolDeEmpleado>();
        servicios.AddScoped<RolActual>();
    }

    public static void MapRoles(this WebApplication app)
    {
        var roles = app.MapRecurso("/api/v1/roles", "Roles");
        MapCatalogo(roles);
        MapDeEmpleados(roles);
    }

    private static void MapCatalogo(RouteGroupBuilder roles)
    {
        roles.MapGet("/", (AdministrarRoles administrar, CancellationToken cancelacion) => administrar.Listar(cancelacion))
            .WithSummary("Catálogo de roles");

        roles.MapGet("/permisos", (AdministrarRoles administrar, CancellationToken cancelacion) =>
                administrar.ListarPermisos(cancelacion))
            .RequierePermiso(Permiso.RolesAdministrar)
            .WithSummary("Permisos de cada rol")
            .ProducesErrores(403);

        roles.MapPost("/", async (
                HttpRequest peticion, AdministrarRoles administrar, RolActual rolActual, CancellationToken cancelacion) =>
            {
                var (nombre, rolBase, permisos) = await RolesEntrada.LeerAlta(peticion, cancelacion);
                var autor = await rolActual.Obtener(cancelacion);
                var rol = await administrar.Crear(nombre, rolBase, permisos, autor.IdEmpleado, cancelacion);
                return Results.Json(rol, statusCode: 201);
            })
            .RequierePermiso(Permiso.RolesAdministrar)
            .WithSummary("Crear un rol a partir de un rol base")
            .WithDescription("Del rol base (`rol`) hereda qué empleados ve y qué vacaciones aprueba.")
            .DocumentaCuerpo<CrearRolRequest>()
            .Produces<PermisosRolDto>(201)
            .ProducesErrores(403, 409);

        roles.MapPatch("/{id_rol}", async (
                string id_rol,
                HttpRequest peticion,
                AdministrarRoles administrar,
                RolActual rolActual,
                CancellationToken cancelacion) =>
            {
                var id = Entrada.IdDeRuta("id_rol", id_rol);
                var nombre = await RolesEntrada.LeerNombre(peticion, cancelacion);
                var autor = await rolActual.Obtener(cancelacion);
                return await administrar.Renombrar(id, nombre, autor.IdEmpleado, cancelacion);
            })
            .RequierePermiso(Permiso.RolesAdministrar)
            .WithSummary("Renombrar un rol (no los originales)")
            .DocumentaCuerpo<RenombrarRolRequest>()
            .ProducesErrores(403, 404, 409);

        roles.MapDelete("/{id_rol}", async (
                string id_rol, AdministrarRoles administrar, RolActual rolActual, CancellationToken cancelacion) =>
            {
                var id = Entrada.IdDeRuta("id_rol", id_rol);
                var autor = await rolActual.Obtener(cancelacion);
                await administrar.DarDeBaja(id, autor.IdEmpleado, cancelacion);
                return Results.NoContent();
            })
            .RequierePermiso(Permiso.RolesAdministrar)
            .WithSummary("Dar de baja un rol (no los originales)")
            .WithDescription("Su nombre queda reservado.")
            .Produces(204)
            .ProducesErrores(403, 404, 409);

        roles.MapPut("/{id_rol}/permisos", async (
                string id_rol,
                HttpRequest peticion,
                AdministrarRoles administrar,
                RolActual rolActual,
                CancellationToken cancelacion) =>
            {
                var id = Entrada.IdDeRuta("id_rol", id_rol);
                var permisos = await RolesEntrada.LeerPermisos(peticion, cancelacion);
                var autor = await rolActual.Obtener(cancelacion);
                return await administrar.EditarPermisos(id, permisos, autor.IdEmpleado, cancelacion);
            })
            .RequierePermiso(Permiso.RolesAdministrar)
            .WithSummary("Sustituir los permisos de un rol")
            .WithDescription(
                "Se aplica desde la siguiente petición. Los permisos fijos no se dan ni se quitan: envíalos solo si el rol "
                + "ya los tiene.")
            .DocumentaCuerpo<EditarPermisosRolRequest>()
            .ProducesErrores(403, 404);
    }

    private static void MapDeEmpleados(RouteGroupBuilder roles)
    {
        roles.MapGet("/me", (
                ClaimsPrincipal usuario, AdministrarRolDeEmpleado administrar, CancellationToken cancelacion) =>
                administrar.VerPropio(usuario.IdUsuario(), cancelacion))
            .WithSummary("Rol del usuario actual")
            .WithDescription("Sin rol asignado, `id_rol`, `nombre` y `rol` son null y `permisos` está vacío.")
            .ProducesErrores(403);

        roles.MapGet("/empleados/{id_empleado}", async (
                string id_empleado,
                AdministrarRolDeEmpleado administrar,
                RolActual rolActual,
                CancellationToken cancelacion) =>
            {
                var solicitante = await rolActual.Obtener(cancelacion);
                return await administrar.Ver(Entrada.IdDeRuta("id_empleado", id_empleado), solicitante, cancelacion);
            })
            .WithSummary("Rol de un empleado (RH, o el propio empleado)")
            .ProducesErrores(403, 404);

        roles.MapPut("/empleados/{id_empleado}", async (
                string id_empleado,
                HttpRequest peticion,
                AdministrarRolDeEmpleado administrar,
                Auditar auditar,
                CancellationToken cancelacion) =>
            {
                var id = Entrada.IdDeRuta("id_empleado", id_empleado);
                var asignado = await administrar.Asignar(
                    id, await RolesEntrada.LeerIdRol(peticion, cancelacion), cancelacion);
                await auditar.Registrar(Accion.RolAsignar, id);
                return asignado;
            })
            .RequierePermiso(Permiso.RolesAdministrar)
            .WithSummary("Asignar o reemplazar el rol de un empleado")
            .DocumentaCuerpo<AsignarRolRequest>()
            .ProducesErrores(403, 404, 409);

        roles.MapDelete("/empleados/{id_empleado}", async (
                string id_empleado,
                AdministrarRolDeEmpleado administrar,
                RolActual rolActual,
                Auditar auditar,
                CancellationToken cancelacion) =>
            {
                var id = Entrada.IdDeRuta("id_empleado", id_empleado);
                var autor = await rolActual.Obtener(cancelacion);
                await administrar.Quitar(id, autor.IdEmpleado, cancelacion);
                await auditar.Registrar(Accion.RolQuitar, id);
                return Results.NoContent();
            })
            .RequierePermiso(Permiso.RolesAdministrar)
            .WithSummary("Quitar el rol de un empleado")
            .Produces(204)
            .ProducesErrores(403, 404, 409);
    }
}
