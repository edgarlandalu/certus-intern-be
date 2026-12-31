using Certus.Api.Shared;

namespace Certus.Api.Modules.Calendario.Domain;

public interface IFechasCalendario
{
    Task<IReadOnlyList<FechaCalendario>> Entre(DateOnly desde, DateOnly hasta, CancellationToken cancelacion);

    Task<FechaCalendario?> Buscar(Guid id, CancellationToken cancelacion);

    Task Crear(FechaCalendario fecha, CancellationToken cancelacion);

    /// <returns>false si la fecha ya no existe.</returns>
    Task<bool> Actualizar(FechaCalendario fecha, CancellationToken cancelacion);

    /// <returns>false si la fecha no existe.</returns>
    Task<bool> Borrar(Guid id, Borrado borrado, CancellationToken cancelacion);
}
