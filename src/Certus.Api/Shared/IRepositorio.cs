namespace Certus.Api.Shared;

public interface IRegistro
{
    Guid Id { get; }
}

public interface IRepositorio<T> where T : class, IRegistro
{
    Task<IReadOnlyList<T>> Listar(CancellationToken cancelacion);

    Task<T?> Buscar(Guid id, CancellationToken cancelacion);

    Task Crear(T registro, CancellationToken cancelacion);

    /// <returns>false si el registro ya no existe.</returns>
    Task<bool> Actualizar(T registro, CancellationToken cancelacion);

    /// <returns>false si el registro no existe.</returns>
    Task<bool> Borrar(Guid id, CancellationToken cancelacion);
}
