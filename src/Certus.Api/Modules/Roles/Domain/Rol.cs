namespace Certus.Api.Modules.Roles.Domain;

/// <summary>Los nombres son los valores guardados en la base y los que usa la API.</summary>
public enum NombreRol
{
    RH,
    GERENCIA_GENERAL,
    GERENTE,
    COORDINADOR,
    EMPLEADO,
}

/// <param name="Base">Decide el alcance y las aprobaciones; el nombre solo se muestra.</param>
public sealed record Rol(Guid Id, string Nombre, NombreRol Base, IReadOnlySet<string> Permisos)
{
    public bool EsOriginal => Nombre == Base.ToString();

    public bool Tiene(string permiso) => Permisos.Contains(permiso);
}
