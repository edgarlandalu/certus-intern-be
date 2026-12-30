namespace Certus.Api.Modules.Auth.Application;

/// <summary>Intentos fallidos por correo, exista o no la cuenta.</summary>
public interface IIntentosDeEntrar
{
    /// <summary>
    /// Cuenta un intento más. Se llama antes de revisar la contraseña: si no, muchas peticiones a la vez pasarían todas.
    /// </summary>
    /// <param name="vencimiento">Cuándo se olvida la cuenta; cada intento contado lo mueve.</param>
    /// <returns>false si ya había <paramref name="maximo"/>.</returns>
    Task<bool> Reservar(
        string correo, int maximo, DateTimeOffset ahora, DateTimeOffset vencimiento, CancellationToken cancelacion);

    Task Olvidar(string correo, CancellationToken cancelacion);
}
