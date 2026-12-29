namespace Certus.Api.Modules.Auth.Application;

/// <param name="PuedeAcceder">El empleado existe y está activo, y la cuenta no está inactiva.</param>
public sealed record SesionGuardada(Guid IdUsuario, DateTimeOffset Vencimiento, bool PuedeAcceder);

public interface ISesiones
{
    Task<SesionGuardada?> Buscar(string hashToken, CancellationToken cancelacion);

    Task Borrar(string hashToken, CancellationToken cancelacion);
}
