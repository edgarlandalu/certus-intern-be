using Certus.Api.Shared;

namespace Certus.Api.Modules.Horarios.Domain;

/// <summary>Los horarios vienen con sus versiones en orden de fecha.</summary>
public interface IHorarios
{
    /// <summary>Por nombre.</summary>
    Task<IReadOnlyList<Horario>> Listar(CancellationToken cancelacion);

    Task<Horario?> Buscar(Guid id, CancellationToken cancelacion);

    /// <summary>
    /// Quien bloquee el mismo horario espera a que termine la transacción. Se llama antes de leer los días de los que
    /// depende lo que se guarda.
    /// </summary>
    Task Bloquear(Guid id, CancellationToken cancelacion);

    /// <exception cref="HorarioRepetidoException">Otro horario tiene ese nombre.</exception>
    Task Crear(Horario horario, CancellationToken cancelacion);

    /// <summary>Guarda solo los campos enviados.</summary>
    /// <exception cref="HorarioRepetidoException">Otro horario tiene ese nombre.</exception>
    Task Editar(Guid id, string? nombre, bool? activo, CancellationToken cancelacion);

    /// <summary>Reemplaza los días que empiezan en esa misma fecha. Se llama en una transacción.</summary>
    Task GuardarDias(Guid id, DiasDeHorario dias, Borrado reemplazo, CancellationToken cancelacion);
}

/// <summary>Por qué se cambió el horario de una persona, y quién y cuándo lo hizo.</summary>
/// <param name="Acuerdo">Dónde consta el acuerdo con la persona, como una cláusula de su contrato.</param>
public sealed record Rastro(string Motivo, string? Acuerdo, Guid IdAutor, DateTimeOffset Fecha);

/// <param name="Hasta">Null si es fija.</param>
public sealed record AsignacionGuardada(
    Guid Id, Guid IdHorario, DateOnly Desde, DateOnly? Hasta, string Motivo, string? Acuerdo);

public interface IAsignaciones
{
    /// <summary>
    /// Quien bloquee a alguna de las mismas personas espera a que termine la transacción. Se llama después de bloquear
    /// el horario y antes de leer lo que tienen asignado.
    /// </summary>
    Task BloquearPersonas(IEnumerable<Guid> idsEmpleado, CancellationToken cancelacion);

    /// <summary>Lo asignado a cada persona. Todas las pedidas vienen en el resultado.</summary>
    Task<IReadOnlyDictionary<Guid, HorarioVigente>> DePersonas(
        IReadOnlyCollection<Guid> idsEmpleado, CancellationToken cancelacion);

    /// <summary>Personas que tienen, tuvieron o tendrán alguno de esos horarios.</summary>
    Task<IReadOnlyList<Guid>> PersonasCon(IReadOnlyCollection<Guid> idsHorario, CancellationToken cancelacion);

    /// <summary>De la más reciente a la más antigua.</summary>
    Task<IReadOnlyList<AsignacionGuardada>> Listar(Guid idEmpleado, CancellationToken cancelacion);

    /// <summary>De quién es la asignación y de qué horario, o null si no existe.</summary>
    Task<(Guid IdEmpleado, Guid IdHorario)?> Buscar(Guid id, CancellationToken cancelacion);

    Task Agregar(
        IReadOnlyDictionary<Guid, Asignacion> porEmpleado, Rastro rastro, CancellationToken cancelacion);

    Task MoverFinal(Guid id, DateOnly hasta, CancellationToken cancelacion);

    Task Borrar(Guid id, Borrado borrado, CancellationToken cancelacion);

    /// <summary>Reemplaza el cambio que ya tuviera ese día. Se llama en una transacción.</summary>
    Task GuardarCambio(Guid idEmpleado, CambioDeDia cambio, Rastro rastro, CancellationToken cancelacion);

    Task BorrarCambio(Guid idEmpleado, DateOnly fecha, Borrado borrado, CancellationToken cancelacion);
}
