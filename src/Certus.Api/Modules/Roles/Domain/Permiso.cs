namespace Certus.Api.Modules.Roles.Domain;

/// <summary>Qué puede hacer un rol; el alcance dice sobre quién.</summary>
public static class Permiso
{
    public const string CalendarioCrear = "calendario.crear";
    public const string CalendarioEditar = "calendario.editar";
    public const string CalendarioBorrar = "calendario.borrar";
    public const string EmpleadosCrear = "empleados.crear";
    public const string EmpleadosEditar = "empleados.editar";
    public const string EmpleadosBorrar = "empleados.borrar";
    public const string UsuariosVer = "usuarios.ver";
    public const string UsuariosEditar = "usuarios.editar";
    public const string UsuariosBorrar = "usuarios.borrar";
    public const string RolesAdministrar = "roles.administrar";
    public const string CatalogosCrear = "catalogos.crear";
    public const string CatalogosEditar = "catalogos.editar";
    public const string CatalogosBorrar = "catalogos.borrar";
    public const string JefesCrear = "jefes.crear";
    public const string JefesDarDeBaja = "jefes.dar_de_baja";
    public const string AccesosAdministrar = "accesos.administrar";
    public const string VacacionesVerTodas = "vacaciones.ver_todas";
    public const string VacacionesCancelarAprobadas = "vacaciones.cancelar_aprobadas";
    public const string VacacionesAjustarSaldo = "vacaciones.ajustar_saldo";
    public const string VacacionesAdministrarMotivos = "vacaciones.administrar_motivos";
    public const string HorariosAdministrar = "horarios.administrar";
    public const string HorariosAsignar = "horarios.asignar";

    // Ningún endpoint lo exige: quién aprueba lo decide el paso de la solicitud.
    private const string VacacionesAprobar = "vacaciones.aprobar";

    /// <summary>En el orden de Python, que es el del mensaje de error.</summary>
    public static readonly IReadOnlyList<string> Todos =
    [
        CalendarioCrear, CalendarioEditar, CalendarioBorrar,
        EmpleadosCrear, EmpleadosEditar, EmpleadosBorrar,
        UsuariosVer, "usuarios.crear", UsuariosEditar, UsuariosBorrar,
        AccesosAdministrar, RolesAdministrar,
        "catalogos.ver", "jefes.ver", CatalogosCrear, CatalogosEditar, CatalogosBorrar,
        JefesCrear, JefesDarDeBaja,
        VacacionesAprobar, VacacionesVerTodas, VacacionesCancelarAprobadas, VacacionesAjustarSaldo,
        VacacionesAdministrarMotivos,
        HorariosAdministrar, HorariosAsignar,
    ];

    /// <summary>
    /// No se dan ni se quitan: con ellos alguien podría volverse RH, ampliar a quién ve o dejar a otro sin acceso; y
    /// quién aprueba vacaciones depende del rol base.
    /// </summary>
    private static readonly HashSet<string> Fijos =
    [
        RolesAdministrar, AccesosAdministrar, JefesCrear, JefesDarDeBaja, UsuariosEditar, UsuariosBorrar,
        VacacionesAprobar,
    ];

    /// <summary>Los de un rol mientras RH no los edite.</summary>
    public static IReadOnlySet<string> Iniciales(NombreRol rolBase) => rolBase switch
    {
        NombreRol.RH => Todos.ToHashSet(),
        NombreRol.EMPLEADO => new HashSet<string>(),
        _ => new HashSet<string> { VacacionesAprobar },
    };

    public static void ExigirFijos(NombreRol rolBase, IReadOnlySet<string> permisos)
    {
        var iniciales = Iniciales(rolBase);
        var alterados = Fijos.Where(fijo => permisos.Contains(fijo) != iniciales.Contains(fijo)).ToArray();
        if (alterados.Length > 0)
        {
            throw new PermisosInvalidosException(rolBase, alterados);
        }
    }
}
