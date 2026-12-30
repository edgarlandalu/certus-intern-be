using System.Security.Claims;
using System.Text.Encodings.Web;
using Certus.Api.Core;
using Certus.Api.Modules.Auth.Application;
using Certus.Api.Modules.Auth.Infrastructure;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;

namespace Certus.Api.Modules.Auth.Presentation;

public sealed class AutenticacionPorSesion(
    IOptionsMonitor<AuthenticationSchemeOptions> opciones,
    ILoggerFactory logs,
    UrlEncoder codificador,
    ValidarSesion validarSesion) : AuthenticationHandler<AuthenticationSchemeOptions>(opciones, logs, codificador)
{
    private const string Esquema = "Bearer";

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        // Las rutas públicas y las que se reenvían a FastAPI no consultan la sesión en C#.
        if (Context.GetEndpoint()?.Metadata.GetMetadata<IAllowAnonymous>() is not null || Request.Token() is not { } token)
        {
            return AuthenticateResult.NoResult();
        }

        var idUsuario = await validarSesion.Ejecutar(token, Context.RequestAborted);
        var identidad = new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, idUsuario.ToString())], Esquema);
        return AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identidad), Esquema));
    }

    protected override Task HandleChallengeAsync(AuthenticationProperties propiedades)
    {
        Response.StatusCode = StatusCodes.Status401Unauthorized;
        Response.Headers.WWWAuthenticate = Esquema;
        return Response.WriteAsJsonAsync(new RespuestaError("Not authenticated"));
    }
}

public static class ModuloAuth
{
    /// <returns>null si la petición no trae un token Bearer.</returns>
    public static string? Token(this HttpRequest peticion)
    {
        var partes = peticion.Headers.Authorization.ToString().Split(' ', 2);
        return partes is [var esquema, { Length: > 0 } token]
            && esquema.Equals("Bearer", StringComparison.OrdinalIgnoreCase)
                ? token
                : null;
    }

    /// <summary>Id de quien hace la petición, en una ruta que exige sesión.</summary>
    public static Guid IdUsuario(this ClaimsPrincipal usuario) =>
        Guid.Parse(usuario.FindFirstValue(ClaimTypes.NameIdentifier)!);

    /// <summary>Toda ruta exige sesión, salvo las marcadas con AllowAnonymous.</summary>
    public static void AddSesionObligatoria(this IServiceCollection servicios)
    {
        servicios.AddScoped<ISesiones, Sesiones>();
        servicios.AddScoped<ValidarSesion>();
        servicios.AddAuthentication("Bearer")
            .AddScheme<AuthenticationSchemeOptions, AutenticacionPorSesion>("Bearer", null);
        servicios.AddAuthorizationBuilder()
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());
    }
}
