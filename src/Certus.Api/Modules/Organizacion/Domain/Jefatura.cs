using Certus.Api.Shared;

namespace Certus.Api.Modules.Organizacion.Domain;

/// <summary>Quién está a cargo de un departamento y a cuál responde.</summary>
/// <param name="IdDepartamentoResponde">Null en la cima de la jerarquía.</param>
/// <param name="IdEmpleado">Null si el jefe es cualquiera que ocupe el puesto.</param>
public sealed record Jefatura(
    Guid Id,
    Guid IdDepartamento,
    Guid IdPuesto,
    Guid? IdDepartamentoResponde,
    Guid? IdEmpleado,
    DateTimeOffset FechaAlta,
    string Estatus = Jefatura.Vigente) : IRegistro
{
    public const string Vigente = "A";
    public const string Baja = "B";
}

public interface IJefaturas
{
    Task<IReadOnlyList<Jefatura>> Listar(CancellationToken cancelacion);

    Task Crear(Jefatura jefatura, CancellationToken cancelacion);

    /// <summary>Conserva la fila como historial.</summary>
    /// <returns>false si la jefatura no existe.</returns>
    Task<bool> DarDeBaja(Guid id, CancellationToken cancelacion);
}
