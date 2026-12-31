using Certus.Api.Core;
using Certus.Api.Modules.Auditoria.Domain;
using Certus.Api.Modules.Auditoria.Presentation;
using Certus.Api.Modules.Roles.Domain;
using Certus.Api.Modules.Roles.Presentation;
using Certus.Api.Modules.Usuarios.Application;
using Certus.Api.Modules.Usuarios.Domain;
using Certus.Api.Modules.Usuarios.Infrastructure;
using Certus.Api.Shared;

namespace Certus.Api.Modules.Usuarios.Presentation;

public static class UsuariosEndpoints
{
    public static void AddUsuarios(this IServiceCollection servicios)
    {
        servicios.AddScoped<IUsuarios, RepositorioUsuarios>();
        servicios.AddScoped<IProteccionDeRh, ProteccionDeRh>();
        servicios.AddScoped<AdministrarUsuarios>();
    }

    public static void MapUsuarios(this WebApplication app)
    {
        var usuarios = app.MapRecurso("/api/v1/usuarios", "Usuarios");

        usuarios.MapGet("/", async (
                string? limit,
                string? offset,
                string? buscar,
                string? id_empleado,
                HttpResponse respuesta,
                AdministrarUsuarios administrar,
                CancellationToken cancelacion) =>
            {
                var (filtro, pagina) = UsuariosEntrada.LeerFiltro(limit, offset, buscar, id_empleado);
                var (registros, total) = await administrar.Listar(filtro, pagina, cancelacion);
                respuesta.Headers[Cors.Total] = total.ToString();
                return registros;
            })
            .RequierePermiso(Permiso.UsuariosVer)
            .WithSummary("Listar las cuentas de acceso")
            .WithDescription(
                "`buscar` toma palabras del correo, sin distinguir acentos. `limit` va de 1 a 100. `X-Total-Count` trae "
                + "el total de todas las páginas.")
            .ProducesErrores(403);

        usuarios.MapGet("/{usuario_id}", (
                string usuario_id, AdministrarUsuarios administrar, CancellationToken cancelacion) =>
                administrar.Ver(Entrada.IdDeRuta("usuario_id", usuario_id), cancelacion))
            .RequierePermiso(Permiso.UsuariosVer)
            .WithSummary("Consultar una cuenta")
            .ProducesErrores(403, 404);

        usuarios.MapPatch("/{usuario_id}", async (
                string usuario_id,
                HttpRequest peticion,
                AdministrarUsuarios administrar,
                Auditar auditar,
                CancellationToken cancelacion) =>
            {
                var id = Entrada.IdDeRuta("usuario_id", usuario_id);
                var email = await UsuariosEntrada.LeerEmail(peticion, cancelacion);
                var usuario = await administrar.CambiarEmail(id, email, cancelacion);
                await auditar.Registrar(Accion.CuentaEditar, id, ["email"]);
                return usuario;
            })
            .RequierePermiso(Permiso.UsuariosEditar)
            .WithSummary("Cambiar el correo de una cuenta")
            .DocumentaCuerpo<EditarUsuarioRequest>()
            .ProducesErrores(403, 404, 409);

        usuarios.MapDelete("/{usuario_id}", async (
                string usuario_id, AdministrarUsuarios administrar, Auditar auditar, CancellationToken cancelacion) =>
            {
                var id = Entrada.IdDeRuta("usuario_id", usuario_id);
                await administrar.Borrar(id, cancelacion);
                await auditar.Registrar(Accion.CuentaBorrar, id);
                return Results.NoContent();
            })
            .RequierePermiso(Permiso.UsuariosBorrar)
            .WithSummary("Borrar una cuenta y cerrar sus sesiones")
            .Produces(204)
            .ProducesErrores(403, 404, 409);
    }
}
