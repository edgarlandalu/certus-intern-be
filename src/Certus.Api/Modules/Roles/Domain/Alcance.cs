namespace Certus.Api.Modules.Roles.Domain;

/// <summary>Quién es el usuario y de qué departamentos ve a los empleados. RH ve a todos.</summary>
public sealed record Alcance(Rol Rol, Guid IdEmpleado, IReadOnlySet<Guid> DepartamentosACargo);
