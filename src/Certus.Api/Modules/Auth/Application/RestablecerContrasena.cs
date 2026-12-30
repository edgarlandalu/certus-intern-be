using Certus.Api.Modules.Auth.Domain;
using Certus.Api.Shared;

namespace Certus.Api.Modules.Auth.Application;

public interface ICuentasRestablecibles
{
    /// <returns>El correo de la cuenta, tenga o no contraseña; null si no existe.</returns>
    Task<string?> BuscarCorreo(Guid idUsuario, CancellationToken cancelacion);

    /// <summary>Guarda una contraseña definida por RH, que la persona debe cambiar.</summary>
    /// <returns>false si la cuenta no existe.</returns>
    Task<bool> Restablecer(Guid idUsuario, string hash, CancellationToken cancelacion);
}

/// <summary>Cierra todas las sesiones de la cuenta y quita el bloqueo por intentos fallidos.</summary>
public sealed class RestablecerContrasena(
    ICuentasRestablecibles cuentas, ICierreDeSesiones sesiones, IIntentosDeEntrar intentos, ITransacciones transacciones)
{
    public async Task Ejecutar(Guid idUsuario, string contrasena, CancellationToken cancelacion)
    {
        var correo = await cuentas.BuscarCorreo(idUsuario, cancelacion) ?? throw new CuentaInexistenteException(idUsuario);
        var hash = Contrasena.Cifrar(contrasena);
        await transacciones.Ejecutar(
            async () =>
            {
                if (!await cuentas.Restablecer(idUsuario, hash, cancelacion))
                {
                    throw new CuentaInexistenteException(idUsuario);
                }

                await sesiones.BorrarDeUsuario(idUsuario, excepto: null, cancelacion);
            },
            cancelacion);
        await intentos.Olvidar(correo.Trim().ToLowerInvariant(), cancelacion);
    }
}
