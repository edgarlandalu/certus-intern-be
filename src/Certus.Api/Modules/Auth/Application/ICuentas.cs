namespace Certus.Api.Modules.Auth.Application;

/// <param name="DebeCambiarla">La contraseña la definió RH.</param>
/// <param name="PuedeAcceder">El empleado existe y está activo, y la cuenta no está inactiva.</param>
public sealed record Cuenta(Guid IdUsuario, string HashContrasena, bool DebeCambiarla, bool PuedeAcceder);

/// <summary>Cuentas con contraseña. Las demás no pueden entrar.</summary>
public interface ICuentas
{
    Task<Cuenta?> BuscarPorCorreo(string correo, CancellationToken cancelacion);

    Task<Cuenta?> Buscar(Guid idUsuario, CancellationToken cancelacion);

    /// <summary>
    /// Cambia el hash solo si sigue siendo el que se verificó. Dentro de una transacción, nadie más lo cambia hasta que
    /// termine.
    /// </summary>
    /// <returns>false si otra petición cambió la contraseña o borró la cuenta.</returns>
    Task<bool> SustituirHash(
        Guid idUsuario, string verificado, string nuevo, bool debeCambiarla, CancellationToken cancelacion);
}
