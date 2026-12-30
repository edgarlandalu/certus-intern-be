using Certus.Api.Shared;

namespace Certus.Api.Modules.Vacaciones.Domain;

public enum TipoSolicitud
{
    VACACIONES,
    PERMISO,
}

/// <summary>Null no filtra. El periodo incluye las que lo tocan, aunque empiecen antes o terminen después.</summary>
/// <param name="Buscar">Palabras del nombre completo del empleado.</param>
public sealed record FiltroSolicitudes(
    Guid? IdEmpleado = null,
    EstatusSolicitud? Estatus = null,
    DateOnly? Desde = null,
    DateOnly? Hasta = null,
    string? Buscar = null,
    TipoSolicitud? Tipo = null);

public interface ISolicitudes
{
    /// <summary>
    /// Quien bloquee al mismo empleado, también en Python, espera a que termine la transacción. Se llama antes de leer
    /// el saldo o las fechas de los que depende lo que se guarda.
    /// </summary>
    Task BloquearEmpleado(Guid idEmpleado, CancellationToken cancelacion);

    Task Crear(Solicitud solicitud, CancellationToken cancelacion);

    Task<Solicitud?> Buscar(Guid id, CancellationToken cancelacion);

    Task<IReadOnlyList<Solicitud>> DeEmpleado(Guid idEmpleado, CancellationToken cancelacion);

    Task<IReadOnlyList<Solicitud>> Pendientes(CancellationToken cancelacion);

    Task<Listado<Solicitud>> Listar(FiltroSolicitudes filtro, Pagina pagina, CancellationToken cancelacion);

    /// <summary>Se llama en una transacción: escribe la solicitud y sus pasos por separado.</summary>
    /// <exception cref="SolicitudNoDisponibleException">Alguien la cambió después de leer la anterior.</exception>
    Task GuardarCambio(Solicitud anterior, Solicitud nueva, CancellationToken cancelacion);
}

public interface IMovimientos
{
    Task<IReadOnlyList<Movimiento>> DeEmpleado(Guid idEmpleado, CancellationToken cancelacion);

    Task Agregar(IEnumerable<Movimiento> movimientos, CancellationToken cancelacion);
}

/// <summary>Los motivos vienen con sus topes ordenados por año.</summary>
public interface IMotivosPermiso
{
    Task<IReadOnlyList<MotivoPermiso>> Listar(CancellationToken cancelacion);

    Task<MotivoPermiso?> Buscar(Guid id, CancellationToken cancelacion);

    /// <exception cref="MotivoRepetidoException">Otro motivo tiene ese nombre.</exception>
    Task Crear(MotivoPermiso motivo, CancellationToken cancelacion);

    /// <summary>Guarda solo los campos enviados.</summary>
    /// <exception cref="MotivoRepetidoException">Otro motivo tiene ese nombre.</exception>
    Task Editar(Guid id, string? nombre, bool? activo, CancellationToken cancelacion);

    /// <summary>Crea el tope de ese año o lo reemplaza. Se llama en una transacción.</summary>
    Task GuardarTope(Guid idMotivo, TopePermiso tope, CancellationToken cancelacion);
}
