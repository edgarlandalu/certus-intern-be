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
    public const string CatalogosCrear = "catalogos.crear";
    public const string CatalogosEditar = "catalogos.editar";
    public const string CatalogosBorrar = "catalogos.borrar";
    public const string EmpleadosCrear = "empleados.crear";
    public const string EmpleadosEditar = "empleados.editar";
    public const string EmpleadosBorrar = "empleados.borrar";
    public const string JefesCrear = "jefes.crear";
    public const string JefesDarDeBaja = "jefes.dar_de_baja";
    public const string UsuariosVer = "usuarios.ver";
    public const string UsuariosEditar = "usuarios.editar";
    public const string UsuariosBorrar = "usuarios.borrar";
}

/// <param name="PermisosEditados">Los que guardó RH, o null si nunca se editó el rol.</param>
public sealed record Rol(NombreRol Base, IReadOnlyCollection<string>? PermisosEditados)
{
    // De inicio solo RH tiene los permisos que exigen los endpoints; vacaciones.aprobar es informativo.
    public bool Tiene(string permiso) => PermisosEditados?.Contains(permiso) ?? Base == NombreRol.RH;
}
