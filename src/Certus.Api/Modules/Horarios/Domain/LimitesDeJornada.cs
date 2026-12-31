namespace Certus.Api.Modules.Horarios.Domain;

public enum TipoAviso
{
    JORNADA_LARGA,
    DOMINGO,
    DESCANSO_OFICIAL,
    EXCEDERA_EL_PROXIMO_ANIO,
}

/// <summary>Algo que la ley permite con condiciones: no impide guardar.</summary>
/// <param name="Fecha">El día, o el lunes de la semana si se refiere a toda ella.</param>
public sealed record Aviso(TipoAviso Tipo, DateOnly Fecha);

/// <summary>Máximos de la LFT, con la reducción gradual del decreto publicado en el DOF el 1 de mayo de 2026.</summary>
public static class LimitesDeJornada
{
    private const int MaximoDiasSeguidos = 6; // Art. 69: un descanso por cada seis días.

    /// <param name="dias">Fechas consecutivas y en orden. Una semana incompleta solo suma los días que trae.</param>
    /// <exception cref="HorarioInvalidoException">La ley prohíbe ese horario.</exception>
    public static void Exigir(IReadOnlyList<DiaDeHorario> dias) => Exigir(dias, DateOnly.MinValue, DateOnly.MaxValue);

    /// <summary>Revisa las horas solo de las semanas que tocan esas fechas; lo demás, de todos los días.</summary>
    /// <param name="dias">Como en la otra versión de este método.</param>
    /// <exception cref="HorarioInvalidoException">La ley prohíbe ese horario.</exception>
    public static void Exigir(IReadOnlyList<DiaDeHorario> dias, DateOnly desde, DateOnly hasta)
    {
        RechazarTurnosEncimados(dias);
        RechazarSinDescanso(dias);
        foreach (var (lunes, minutos) in MinutosPorSemana(dias).Where(s => s.Lunes <= hasta && s.Lunes.AddDays(6) >= desde))
        {
            var maximo = MaximoSemanal(AnioDeLaSemana(lunes));
            if (minutos > maximo)
            {
                throw new HorarioInvalidoException(
                    $"La semana del {lunes:yyyy-MM-dd} pasa del máximo de {maximo / 60} horas");
            }
        }
    }

    /// <param name="dias">Fechas consecutivas y en orden.</param>
    public static IReadOnlyList<Aviso> Avisos(
        IReadOnlyList<DiaDeHorario> dias, IReadOnlySet<DateOnly> descansosOficiales) =>
    [
        .. dias.SelectMany(dia => AvisosDelDia(dia, descansosOficiales)),
        .. MinutosPorSemana(dias)
            .Where(semana => semana.Minutos > MaximoSemanal(AnioDeLaSemana(semana.Lunes) + 1))
            .Select(semana => new Aviso(TipoAviso.EXCEDERA_EL_PROXIMO_ANIO, semana.Lunes)),
    ];

    /// <summary>En minutos.</summary>
    public static int MaximoSemanal(int anio) => 60 * anio switch
    {
        <= 2026 => 48,
        2027 => 46,
        2028 => 44,
        2029 => 42,
        _ => 40,
    };

    /// <summary>Art. 61.</summary>
    private static int MaximoDiario(TipoJornada tipo) => tipo switch
    {
        TipoJornada.DIURNA => 8 * 60,
        TipoJornada.MIXTA => 450,
        _ => 7 * 60,
    };

    private static void RechazarTurnosEncimados(IReadOnlyList<DiaDeHorario> dias)
    {
        foreach (var (anterior, siguiente) in dias.Zip(dias.Skip(1)))
        {
            if (anterior.Jornada is { TerminaAlDiaSiguiente: true } turno && siguiente.Jornada?.Entrada < turno.Salida)
            {
                throw new HorarioInvalidoException(
                    $"El turno del {siguiente.Fecha:yyyy-MM-dd} empieza antes de que termine el del día anterior");
            }
        }
    }

    private static void RechazarSinDescanso(IReadOnlyList<DiaDeHorario> dias)
    {
        var seguidos = 0;
        foreach (var dia in dias)
        {
            seguidos = dia.Jornada is null ? 0 : seguidos + 1;
            if (seguidos > MaximoDiasSeguidos)
            {
                throw new HorarioInvalidoException(
                    $"Debe haber un descanso por cada {MaximoDiasSeguidos} días de trabajo: falta al {dia.Fecha:yyyy-MM-dd}");
            }
        }
    }

    private static IEnumerable<Aviso> AvisosDelDia(DiaDeHorario dia, IReadOnlySet<DateOnly> descansosOficiales)
    {
        if (dia.Jornada is not { } jornada)
        {
            yield break;
        }

        if (jornada.MinutosTrabajados > MaximoDiario(jornada.Tipo))
        {
            yield return new(TipoAviso.JORNADA_LARGA, dia.Fecha);
        }

        if (dia.Fecha.DayOfWeek is DayOfWeek.Sunday)
        {
            yield return new(TipoAviso.DOMINGO, dia.Fecha);
        }

        if (descansosOficiales.Contains(dia.Fecha))
        {
            yield return new(TipoAviso.DESCANSO_OFICIAL, dia.Fecha);
        }
    }

    private static IEnumerable<(DateOnly Lunes, int Minutos)> MinutosPorSemana(IReadOnlyList<DiaDeHorario> dias) =>
        dias.GroupBy(dia => dia.Fecha.Lunes())
            .Select(semana => (semana.Key, semana.Sum(dia => dia.Jornada?.MinutosTrabajados ?? 0)));

    /// <summary>El del domingo: el máximo baja cada año, así que es el menor si la semana cruza de año.</summary>
    private static int AnioDeLaSemana(DateOnly lunes) => lunes.AddDays(6).Year;
}
