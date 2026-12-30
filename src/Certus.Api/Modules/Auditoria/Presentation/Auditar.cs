using System.Net;
using Certus.Api.Modules.Auditoria.Application;
using Certus.Api.Modules.Auditoria.Infrastructure;
using Certus.Api.Modules.Auth.Presentation;

namespace Certus.Api.Modules.Auditoria.Presentation;

/// <summary>Registra una acción con el usuario y la IP de la petición actual.</summary>
public sealed class Auditar(RegistrarAccion registrar, IHttpContextAccessor http)
{
    /// <param name="campos">Nombres de los campos enviados, nunca sus valores.</param>
    public Task Registrar(string accion, Guid? registro = null, string[]? campos = null)
    {
        var contexto = http.HttpContext!;
        var idAutor = contexto.User.IdUsuario();

        // La acción ya se guardó: su rastro no se cancela aunque el cliente se desconecte.
        return registrar.Ejecutar(
            accion, registro, campos ?? [], idAutor, Ip(contexto.Connection.RemoteIpAddress), CancellationToken.None);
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
