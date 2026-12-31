namespace Certus.Api.Modules.Vacaciones.Domain;

/// <summary>Rol base de una persona, con los mismos nombres que en roles.</summary>
public enum RolBase
{
    RH,
    GERENCIA_GENERAL,
    GERENTE,
    COORDINADOR,
    EMPLEADO,
}

public enum NivelAprobacion
{
    COORDINADOR,
    GERENTE,
    GERENCIA_GENERAL,
    RH,
    GERENTE_RH,
}

public static class RutaDeAprobacion
{
    /// <param name="esGerenteDeRh">Tiene rol RH y está a cargo de su propio departamento.</param>
    /// <param name="encargados">Roles de las otras personas activas a cargo del departamento de quien solicita.</param>
    public static IReadOnlyList<NivelAprobacion> Definir(
        RolBase rol, bool esGerenteDeRh, IReadOnlySet<RolBase> encargados) => rol switch
    {
        RolBase.GERENCIA_GENERAL => [NivelAprobacion.RH],
        RolBase.RH when esGerenteDeRh => [NivelAprobacion.GERENCIA_GENERAL],
        RolBase.RH => [Vigente(NivelAprobacion.GERENTE_RH, encargados)],
        RolBase.GERENTE => [NivelAprobacion.GERENCIA_GENERAL, NivelAprobacion.RH],
        RolBase.COORDINADOR => [Vigente(NivelAprobacion.GERENTE, encargados), NivelAprobacion.RH],
        _ => [Vigente(NivelAprobacion.COORDINADOR, encargados), NivelAprobacion.RH],
    };

    /// <summary>El mismo nivel o, si nadie a cargo del departamento lo tiene, el que le sigue.</summary>
    public static NivelAprobacion Vigente(NivelAprobacion nivel, IReadOnlySet<RolBase> encargados) => nivel switch
    {
        NivelAprobacion.COORDINADOR when !encargados.Contains(RolBase.COORDINADOR) =>
            Vigente(NivelAprobacion.GERENTE, encargados),
        NivelAprobacion.GERENTE when !encargados.Contains(RolBase.GERENTE) => NivelAprobacion.GERENCIA_GENERAL,
        NivelAprobacion.GERENTE_RH when !encargados.Contains(RolBase.RH) => NivelAprobacion.GERENCIA_GENERAL,
        _ => nivel,
    };
}
