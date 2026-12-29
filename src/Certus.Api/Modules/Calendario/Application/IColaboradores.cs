namespace Certus.Api.Modules.Calendario.Application;

public sealed record Colaborador(string Nombre, DateOnly FechaNacimiento);

/// <summary>Lo que calendario necesita de empleados.</summary>
public interface IColaboradores
{
    Task<IReadOnlyList<Colaborador>> ActivosConNacimiento(CancellationToken cancelacion);
}
