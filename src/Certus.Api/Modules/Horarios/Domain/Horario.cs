namespace Certus.Api.Modules.Horarios.Domain;

/// <summary>Días de trabajo de un horario a partir de una fecha. Un día que no aparece es de descanso.</summary>
public sealed record DiasDeHorario(DateOnly Desde, IReadOnlyDictionary<DayOfWeek, Jornada> Dias);

/// <summary>Cambiar sus días agrega una versión nueva; las anteriores se conservan.</summary>
public sealed record Horario(IReadOnlyList<DiasDeHorario> Versiones)
{
    /// <summary>Null si en esa fecha el horario aún no tenía días.</summary>
    public DiasDeHorario? VersionDel(DateOnly fecha) =>
        Versiones.Where(version => version.Desde <= fecha).MaxBy(version => version.Desde);
}
