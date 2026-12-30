using Certus.Api.Modules.Auth.Domain;
using Certus.Api.Shared;

namespace Certus.Api.Modules.Auth.Application;

public sealed record SesionDto(string Token, Guid IdUsuario, DateTime ExpiraEn, bool DebeCambiarPassword);

public sealed class Entrar(
    ICuentas cuentas,
    IAperturaDeSesiones sesiones,
    IIntentosDeEntrar intentos,
    ITransacciones transacciones,
    TimeProvider reloj)
{
    private const int MaximoIntentos = 5;
    private static readonly TimeSpan Bloqueo = TimeSpan.FromMinutes(15);
    private static readonly TimeSpan Duracion = TimeSpan.FromHours(8);

    public async Task<SesionDto> Ejecutar(string email, string contrasena, CancellationToken cancelacion)
    {
        var correo = email.Trim().ToLowerInvariant();
        var ahora = reloj.GetUtcNow();

        // Antes del hash, que es costoso a propósito.
        if (!await intentos.Reservar(correo, MaximoIntentos, ahora, ahora + Bloqueo, cancelacion))
        {
            throw new DemasiadosIntentosException();
        }

        // Otra petición pudo cambiar el hash mientras se verificaba: si solo lo recalculó, el segundo intento entra.
        var sesion = await Intentar(correo, contrasena, cancelacion)
            ?? await Intentar(correo, contrasena, cancelacion)
            ?? throw new CredencialesInvalidasException();

        await intentos.Olvidar(correo, cancelacion);
        await sesiones.BorrarVencidas(ahora, cancelacion);
        return sesion;
    }

    /// <returns>null si el hash cambió después de verificarlo.</returns>
    private async Task<SesionDto?> Intentar(string correo, string contrasena, CancellationToken cancelacion)
    {
        var cuenta = await cuentas.BuscarPorCorreo(correo, cancelacion);
        var coincide = Contrasena.Coincide(contrasena, cuenta?.HashContrasena ?? Contrasena.HashSinCuenta);
        if (cuenta is not { PuedeAcceder: true } || !coincide)
        {
            throw new CredencialesInvalidasException();
        }

        var hash = Contrasena.NecesitaRecalcularse(cuenta.HashContrasena)
            ? Contrasena.Cifrar(contrasena)
            : cuenta.HashContrasena;
        return await AbrirSesion(cuenta, hash, cancelacion);
    }

    /// <summary>
    /// Bloquea la cuenta mientras crea la sesión. Así, restablecer la contraseña ocurre antes, y esta sesión no se abre,
    /// o después, y la cierra.
    /// </summary>
    private async Task<SesionDto?> AbrirSesion(Cuenta cuenta, string hash, CancellationToken cancelacion)
    {
        var (token, ahora) = (TokenDeSesion.Nuevo(), reloj.GetUtcNow());
        var abierta = false;
        await transacciones.Ejecutar(
            async () =>
            {
                abierta = await cuentas.SustituirHash(
                    cuenta.IdUsuario, cuenta.HashContrasena, hash, cuenta.DebeCambiarla, cancelacion);
                if (abierta)
                {
                    await sesiones.Crear(
                        TokenDeSesion.Hash(token), cuenta.IdUsuario, ahora, ahora + Duracion, cancelacion);
                }
            },
            cancelacion);

        return abierta
            ? new SesionDto(token, cuenta.IdUsuario, (ahora + Duracion).UtcDateTime, cuenta.DebeCambiarla)
            : null;
    }
}
