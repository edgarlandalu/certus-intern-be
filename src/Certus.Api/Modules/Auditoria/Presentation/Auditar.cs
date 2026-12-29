using System.Net;
using System.Security.Claims;
using Certus.Api.Modules.Auditoria.Application;
using Certus.Api.Modules.Auditoria.Infrastructure;

namespace Certus.Api.Modules.Auditoria.Presentation;

/// <summary>Registra una acción con el usuario y la IP de la petición actual.</summary>
public sealed class Auditar(RegistrarAccion registrar, IHttpContextAccessor http)
{
    public Task Registrar(string accion, Guid registro)
    {
        var contexto = http.HttpContext!;
        var idAutor = Guid.Parse(contexto.User.FindFirstValue(ClaimTypes.NameIdentifier)!);

        // La acción ya se guardó: su rastro no se cancela aunque el cliente se desconecte.
        return registrar.Ejecutar(
            accion, registro, idAutor, Ip(contexto.Connection.RemoteIpAddress), CancellationToken.None);
    }

    private static string? Ip(IPAddress? direccion) =>
        (direccion is { IsIPv4MappedToIPv6: true } ? direccion.MapToIPv4() : direccion)?.ToString();
}

public static class ModuloAuditoria
{
    public static void AddAuditoria(this IServiceCollection servicios)
    {
        servicios.AddHttpContextAccessor();
        servicios.AddScoped<IRegistrosAuditoria, RegistrosAuditoria>();
        servicios.AddScoped<RegistrarAccion>();
        servicios.AddScoped<Auditar>();
    }
}
