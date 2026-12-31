namespace Certus.Api.Modules.Horarios.Domain;

/// <summary>Días de trabajo de un horario a partir de una fecha. Un día que no aparece es de descanso.</summary>
public sealed record DiasDeHorario(DateOnly Desde, IReadOnlyDictionary<DayOfWeek, Jornada> Dias)
{
    public int MinutosPorSemana => Dias.Values.Sum(jornada => jornada.MinutosTrabajados);

    /// <summary>La semana de esa fecha y el lunes siguiente, al que puede alcanzar el turno del domingo.</summary>
    public IReadOnlyList<DiaDeHorario> Semana(DateOnly fecha) =>
        [.. Enumerable.Range(0, 8).Select(fecha.Lunes().AddDays)
            .Select(dia => new DiaDeHorario(dia, OrigenHorario.FIJO, Dias.GetValueOrDefault(dia.DayOfWeek)))];
}

/// <summary>Cambiar sus días agrega una versión nueva; las anteriores se conservan.</summary>
/// <param name="Versiones">En orden de fecha.</param>
public sealed record Horario(Guid Id, string Nombre, bool Activo, IReadOnlyList<DiasDeHorario> Versiones)
{
    private const int MaximoAniosDeAnticipacion = 5;

    /// <param name="dias">Pueden empezar en el pasado, para quien ya trabajaba así.</param>
    public static Horario Nuevo(string nombre, DiasDeHorario dias, DateOnly hoy)
    {
        ExigirValidos(dias, hoy);
        return new(Guid.NewGuid(), nombre, Activo: true, [dias]);
    }

    /// <summary>Reemplaza los días desde esa fecha hasta el siguiente cambio ya programado.</summary>
    public Horario ConDias(DiasDeHorario nuevos, DateOnly hoy)
    {
        if (nuevos.Desde < hoy)
        {
            throw new HorarioInvalidoException("Los días de un horario solo cambian desde hoy o después");
        }

        ExigirValidos(nuevos, hoy);
        var cambiado = this with
        {
            Versiones =
            [
                .. Versiones.Where(version => version.Desde != nuevos.Desde).Append(nuevos).OrderBy(version => version.Desde),
            ],
        };

        // En la semana del cambio se trabajan días de las dos versiones, también al llegar a la siguiente programada.
        foreach (var cambio in cambiado.Versiones.Select(v => v.Desde).Where(desde => desde >= nuevos.Desde).Take(2))
        {
            LimitesDeJornada.Exigir(
                new HorarioVigente([new Asignacion(cambiado, DateOnly.MinValue, Hasta: null)], [])
                    .Entre(cambio.AddDays(-6), cambio.AddDays(6)));
        }

        return cambiado;
    }

    /// <summary>Null si en esa fecha el horario aún no tenía días.</summary>
    public DiasDeHorario? VersionDel(DateOnly fecha) =>
        Versiones.Where(version => version.Desde <= fecha).MaxBy(version => version.Desde);

    /// <summary>De la semana más larga de ese año; 0 si aún no tenía días.</summary>
    public int MinutosPorSemanaEn(int anio) =>
        Versiones.Where(version => version.Desde.Year == anio)
            .Append(VersionDel(new DateOnly(anio, 1, 1)))
            .Max(version => version?.MinutosPorSemana ?? 0);

    private static void ExigirValidos(DiasDeHorario dias, DateOnly hoy)
    {
        if (dias.Desde > hoy.AddYears(MaximoAniosDeAnticipacion))
        {
            throw new HorarioInvalidoException(
                $"Un horario se programa con {MaximoAniosDeAnticipacion} años de anticipación como máximo");
        }

        // Si empezó en el pasado, importa que cumpla la ley de hoy.
        LimitesDeJornada.Exigir(dias.Semana(dias.Desde > hoy ? dias.Desde : hoy));
    }
}
