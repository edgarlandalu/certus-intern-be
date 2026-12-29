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

public static class Permiso
{
    public const string CalendarioCrear = "calendario.crear";
    public const string CalendarioEditar = "calendario.editar";
    public const string CalendarioBorrar = "calendario.borrar";
}

/// <param name="PermisosEditados">Los que guardó RH, o null si nunca se editó el rol.</param>
public sealed record Rol(NombreRol Base, IReadOnlyCollection<string>? PermisosEditados)
{
    // De inicio solo RH tiene los permisos que exigen los endpoints; vacaciones.aprobar es informativo.
    public bool Tiene(string permiso) => PermisosEditados?.Contains(permiso) ?? Base == NombreRol.RH;
}
