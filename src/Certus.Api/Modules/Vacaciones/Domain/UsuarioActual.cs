namespace Certus.Api.Modules.Vacaciones.Domain;

/// <summary>Persona activa a cargo de un departamento.</summary>
public sealed record Encargado(Guid IdEmpleado, RolBase Rol);

/// <summary>Quién hace la petición, a quién alcanza y qué permisos de vacaciones tiene.</summary>
public sealed record UsuarioActual(
    Guid IdEmpleado,
    RolBase Rol,
    IReadOnlySet<Guid> DepartamentosACargo,
    bool VeTodas = false,
    bool CancelaAprobadas = false,
    bool AdministraMotivos = false)
{
    /// <summary>Puede cambiar datos de esa persona. Solo RH alcanza a todos.</summary>
    public bool Alcanza(Guid idEmpleado, Guid? idDepartamento) =>
        Rol is RolBase.RH || (idEmpleado != IdEmpleado && EstaACargo(idDepartamento));

    public bool EstaACargo(Guid? idDepartamento) => idDepartamento is { } id && DepartamentosACargo.Contains(id);

    /// <summary>
    /// Le toca resolver un paso de ese nivel. Si el nivel se quedó sin encargado después de la solicitud, le toca al que
    /// le sigue. Nadie resuelve su propia solicitud.
    /// </summary>
    /// <param name="idDepartamento">El de quien solicita.</param>
    /// <param name="encargados">Los de ese departamento.</param>
    public bool PuedeResolver(
        NivelAprobacion nivel, Guid idSolicitante, Guid? idDepartamento, IEnumerable<Encargado> encargados)
    {
        if (idSolicitante == IdEmpleado)
        {
            return false;
        }

        if (Tiene(nivel, idDepartamento))
        {
            return true;
        }

        if (Rol is not (RolBase.GERENTE or RolBase.GERENCIA_GENERAL))
        {
            return false;
        }

        var otros = encargados.Where(e => e.IdEmpleado != idSolicitante).Select(e => e.Rol).ToHashSet();
        return Tiene(RutaDeAprobacion.Vigente(nivel, otros), idDepartamento);
    }

    private bool Tiene(NivelAprobacion nivel, Guid? idDepartamento) => nivel switch
    {
        NivelAprobacion.COORDINADOR => Rol is RolBase.COORDINADOR && EstaACargo(idDepartamento),
        NivelAprobacion.GERENTE => Rol is RolBase.GERENTE && EstaACargo(idDepartamento),
        NivelAprobacion.GERENTE_RH => Rol is RolBase.RH && EstaACargo(idDepartamento),
        NivelAprobacion.GERENCIA_GENERAL => Rol is RolBase.GERENCIA_GENERAL,
        _ => Rol is RolBase.RH,
    };
}
