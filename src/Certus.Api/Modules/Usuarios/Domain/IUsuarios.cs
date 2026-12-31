using Certus.Api.Shared;

namespace Certus.Api.Modules.Usuarios.Domain;

/// <summary>Null no filtra.</summary>
/// <param name="Buscar">Palabras del correo.</param>
public sealed record FiltroUsuarios(string? Buscar = null, Guid? IdEmpleado = null);

public interface IUsuarios
{
    Task<Listado<Usuario>> Listar(FiltroUsuarios filtro, Pagina pagina, CancellationToken cancelacion);

    Task<Usuario?> Buscar(Guid id, CancellationToken cancelacion);

    /// <returns>false si la cuenta no existe.</returns>
    /// <exception cref="CorreoRegistradoException">Otra cuenta tiene ese correo.</exception>
    Task<bool> CambiarEmail(Guid id, string email, CancellationToken cancelacion);

    /// <summary>Cierra también sus sesiones.</summary>
    /// <returns>false si la cuenta no existe.</returns>
    Task<bool> Borrar(Guid id, CancellationToken cancelacion);
}
