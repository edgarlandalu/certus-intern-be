namespace Certus.Api.Modules.Auth.Application;

/// <param name="PuedeAcceder">El empleado existe y está activo, y la cuenta no está inactiva.</param>
public sealed record SesionGuardada(Guid IdUsuario, DateTimeOffset Vencimiento, bool PuedeAcceder);

public interface ISesiones
{
    Task<SesionGuardada?> Buscar(string hashToken, CancellationToken cancelacion);

    Task Borrar(string hashToken, CancellationToken cancelacion);
}

public interface IAperturaDeSesiones
{
    Task Crear(
        string hashToken, Guid idUsuario, DateTimeOffset creacion, DateTimeOffset vencimiento, CancellationToken cancelacion);

    /// <summary>Borra las de todos, para que la tabla no crezca sin fin.</summary>
    Task BorrarVencidas(DateTimeOffset ahora, CancellationToken cancelacion);
}

public interface ICierreDeSesiones
{
    /// <param name="excepto">Hash del token de la sesión que sigue abierta.</param>
    Task BorrarDeUsuario(Guid idUsuario, string? excepto, CancellationToken cancelacion);
}
