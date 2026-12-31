namespace Certus.Api.Modules.Horarios.Domain;

/// <summary>Quién hace la petición y a quién alcanza.</summary>
public sealed record UsuarioActual(Guid IdEmpleado, bool EsRh, IReadOnlySet<Guid> DepartamentosACargo)
{
    /// <summary>Solo RH alcanza a todos.</summary>
    public bool Alcanza(Persona persona) =>
        EsRh || (persona.IdDepartamento is { } departamento && DepartamentosACargo.Contains(departamento));
}

public sealed record Persona(Guid Id, string Nombre, DateOnly? Alta, Guid? IdDepartamento, bool Activa)
{
    public void ExigirActiva()
    {
        if (!Activa)
        {
            throw new HorarioInvalidoException("No está en activo");
        }
    }
}
