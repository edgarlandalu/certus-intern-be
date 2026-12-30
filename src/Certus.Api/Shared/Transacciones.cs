namespace Certus.Api.Shared;

public interface ITransacciones
{
    /// <summary>Guarda todo lo que hace la acción o, si falla, nada. Conserva los bloqueos hasta terminar.</summary>
    Task Ejecutar(Func<Task> accion, CancellationToken cancelacion);
}

public sealed class Transacciones(CertusDbContext db) : ITransacciones
{
    public async Task Ejecutar(Func<Task> accion, CancellationToken cancelacion)
    {
        await using var transaccion = await db.Database.BeginTransactionAsync(cancelacion);
        await accion();
        await transaccion.CommitAsync(cancelacion);
    }
}
