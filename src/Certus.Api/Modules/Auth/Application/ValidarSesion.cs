using System.Security.Cryptography;
using System.Text;
using Certus.Api.Modules.Auth.Domain;

namespace Certus.Api.Modules.Auth.Application;

/// <summary>Se ejecuta en cada petición, sin caché: una baja corta el acceso de inmediato.</summary>
public sealed class ValidarSesion(ISesiones sesiones, TimeProvider reloj)
{
    public async Task<Guid> Ejecutar(string token, CancellationToken cancelacion)
    {
        var hash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
        var sesion = await sesiones.Buscar(hash, cancelacion)
            ?? throw new TokenInvalidoException("Token inválido");

        if (sesion.Vencimiento <= reloj.GetUtcNow())
        {
            await sesiones.Borrar(hash, cancelacion);
            throw new TokenInvalidoException("Token expirado");
        }

        if (!sesion.PuedeAcceder)
        {
            await sesiones.Borrar(hash, cancelacion);
            throw new TokenInvalidoException("El usuario ya no tiene acceso");
        }

        return sesion.IdUsuario;
    }
}
