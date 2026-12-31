using Certus.Api.Modules.Auth.Domain;
using Certus.Api.Shared;

namespace Certus.Api.Modules.Auth.Application;

/// <summary>Cierra las demás sesiones de la persona; la que hace la petición sigue abierta.</summary>
public sealed class CambiarMiContrasena(ICuentas cuentas, ICierreDeSesiones sesiones, ITransacciones transacciones)
{
    public async Task Ejecutar(
        Guid idUsuario, string token, string actual, string nueva, CancellationToken cancelacion)
    {
        if (nueva == actual)
        {
            throw new ContrasenaRepetidaException();
        }

        var cuenta = await cuentas.Buscar(idUsuario, cancelacion);
        if (cuenta is null || !Contrasena.Coincide(actual, cuenta.HashContrasena))
        {
            throw new ContrasenaIncorrectaException();
        }

        var hash = Contrasena.Cifrar(nueva);
        await transacciones.Ejecutar(
            async () =>
            {
                // Si RH la restableció mientras tanto, la contraseña verificada ya no es la actual.
                if (!await cuentas.SustituirHash(
                    idUsuario, cuenta.HashContrasena, hash, debeCambiarla: false, cancelacion))
                {
                    throw new ContrasenaIncorrectaException();
                }

                await sesiones.BorrarDeUsuario(idUsuario, TokenDeSesion.Hash(token), cancelacion);
            },
            cancelacion);
    }
}
