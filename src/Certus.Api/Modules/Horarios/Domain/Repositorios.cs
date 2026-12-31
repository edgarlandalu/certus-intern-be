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
    Task GuardarDias(Guid id, DiasDeHorario dias, CancellationToken cancelacion);
}
