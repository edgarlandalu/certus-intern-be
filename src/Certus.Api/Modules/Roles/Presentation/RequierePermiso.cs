using System.Security.Claims;
using Certus.Api.Modules.Roles.Application;
using Microsoft.AspNetCore.Authorization;

namespace Certus.Api.Modules.Roles.Presentation;

public sealed record PermisoRequerido(string Permiso) : IAuthorizationRequirement;

public sealed class VerificadorDePermiso(ExigirPermiso exigirPermiso, IHttpContextAccessor http)
    : AuthorizationHandler<PermisoRequerido>
{
    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext contexto, PermisoRequerido requisito)
    {
        // Sin usuario no se aprueba el requisito y la petición termina en 401.
        if (contexto.User.FindFirstValue(ClaimTypes.NameIdentifier) is { } idUsuario)
        {
            var cancelacion = http.HttpContext?.RequestAborted ?? CancellationToken.None;
            await exigirPermiso.Ejecutar(Guid.Parse(idUsuario), requisito.Permiso, cancelacion);
            contexto.Succeed(requisito);
        }
    }
}

public static class ModuloRoles
{
    public static void AddPermisos(this IServiceCollection servicios)
    {
        servicios.AddHttpContextAccessor();
        servicios.AddScoped<IRoles, Infrastructure.Roles>();
        servicios.AddScoped<IOrganigrama, Infrastructure.Organigrama>();
        servicios.AddScoped<IPersonasDeRh, Infrastructure.PersonasDeRh>();
        servicios.AddScoped<ExigirPermiso>();
        servicios.AddScoped<ResolverAlcance>();
        servicios.AddScoped<ProtegerUltimoRh>();
        servicios.AddScoped<IAuthorizationHandler, VerificadorDePermiso>();
    }

    /// <summary>Responde 403 si el rol del usuario no tiene el permiso, antes de leer los datos de la petición.</summary>
    public static RouteHandlerBuilder RequierePermiso(this RouteHandlerBuilder endpoint, string permiso) =>
        endpoint.RequireAuthorization(politica => politica
            .RequireAuthenticatedUser()
            .AddRequirements(new PermisoRequerido(permiso)));
}
