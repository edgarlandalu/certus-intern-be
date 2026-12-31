namespace Certus.Api.Modules.Horarios.Domain;

public enum OrigenHorario
{
    SIN_HORARIO,
    FIJO,
    TEMPORAL,
    CAMBIO,
}

/// <param name="Jornada">Null si descansa o no tiene horario.</param>
public sealed record DiaDeHorario(DateOnly Fecha, OrigenHorario Origen, Jornada? Jornada);

/// <summary>
/// Qué le toca a una persona cada día: rige el cambio del día, luego la temporal y luego la última fija. Cada operación
/// devuelve el resultado solo si cumple la ley; el pasado no se modifica.
/// </summary>
public sealed record HorarioVigente(IReadOnlyList<Asignacion> Asignaciones, IReadOnlyList<CambioDeDia> Cambios)
{
    private const int MaximoAniosDeHistorial = 100;

    public DiaDeHorario Del(DateOnly fecha)
    {
        if (Cambios.FirstOrDefault(cambio => cambio.Fecha == fecha) is { } cambio)
        {
            return new(fecha, OrigenHorario.CAMBIO, cambio.Jornada);
        }

        var asignacion = Asignaciones
            .Where(asignacion => asignacion.Incluye(fecha))
            .OrderByDescending(asignacion => asignacion.EsTemporal)
            .ThenByDescending(asignacion => asignacion.Desde)
            .FirstOrDefault();
        if (asignacion?.Versiones.Vigente(fecha) is not { } version)
        {
            return new(fecha, OrigenHorario.SIN_HORARIO, Jornada: null);
        }

        var origen = asignacion.EsTemporal ? OrigenHorario.TEMPORAL : OrigenHorario.FIJO;
        return new(fecha, origen, version.Dias.GetValueOrDefault(fecha.DayOfWeek));
    }

    /// <summary>Un elemento por fecha, en orden, con los dos extremos incluidos.</summary>
    public IReadOnlyList<DiaDeHorario> Entre(DateOnly desde, DateOnly hasta) =>
        [.. Enumerable.Range(0, hasta.DayNumber - desde.DayNumber + 1).Select(dia => Del(desde.AddDays(dia)))];

    /// <param name="alta">El primer horario de una persona puede empezar en el pasado, pero no antes de su alta.</param>
    /// <exception cref="AsignacionEncimadaException">Otra temporal incluye esas fechas, u otra fija empieza ese día.</exception>
    public HorarioVigente Con(Asignacion nueva, DateOnly? alta, DateOnly hoy)
    {
        ExigirInicio(nueva.Desde, alta, hoy);
        if (nueva.Hasta is { } hasta)
        {
            ExigirFinal(nueva, hasta, hoy);
        }

        if (nueva.Versiones.Vigente(nueva.Desde) is null)
        {
            throw new HorarioInvalidoException($"Ese horario aún no tiene días el {nueva.Desde:yyyy-MM-dd}");
        }

        ExigirSinEncimar(nueva);
        var cambiado = this with { Asignaciones = [.. Asignaciones, nueva] };
        return cambiado.Exigir(nueva.Desde, cambiado.UltimoDia(nueva), hoy);
    }

    /// <summary>Alarga o acorta una temporal que no ha terminado.</summary>
    public HorarioVigente ConFinal(Guid idAsignacion, DateOnly hasta, DateOnly hoy)
    {
        var anterior = Asignaciones.Single(asignacion => asignacion.Id == idAsignacion);
        if (anterior.Hasta is not { } final)
        {
            throw new HorarioInvalidoException("Solo una asignación temporal tiene fecha final");
        }

        if (final < hoy || hasta < hoy)
        {
            throw new HorarioInvalidoException("El final solo se mueve desde hoy o después");
        }

        var nueva = anterior with { Hasta = hasta };
        ExigirFinal(nueva, hasta, hoy);
        ExigirSinEncimar(nueva);
        var (primero, ultimo) = final < hasta ? (final, hasta) : (hasta, final);
        return (this with { Asignaciones = [.. Asignaciones.Select(a => a.Id == idAsignacion ? nueva : a)] })
            .Exigir(primero.AddDays(1), ultimo, hoy);
    }

    /// <summary>Quita una asignación que aún no rige en ningún día pasado.</summary>
    public HorarioVigente Sin(Guid idAsignacion, DateOnly hoy)
    {
        var borrada = Asignaciones.Single(asignacion => asignacion.Id == idAsignacion);
        if (borrada.Desde < hoy)
        {
            throw new HorarioInvalidoException("Solo se borra una asignación que empieza hoy o después");
        }

        return (this with { Asignaciones = [.. Asignaciones.Where(asignacion => asignacion.Id != idAsignacion)] })
            .Exigir(borrada.Desde, UltimoDia(borrada), hoy);
    }

    /// <summary>Reemplaza el cambio que ya tuviera ese día.</summary>
    public HorarioVigente Con(CambioDeDia cambio, DateOnly hoy)
    {
        ExigirDesdeHoy(cambio.Fecha, hoy);
        ExigirProgramable(cambio.Fecha, hoy);
        return (this with { Cambios = [.. Cambios.Where(otro => otro.Fecha != cambio.Fecha), cambio] })
            .Exigir(cambio.Fecha, cambio.Fecha, hoy);
    }

    /// <exception cref="CambioNoEncontradoException">Ese día no tiene un cambio.</exception>
    public HorarioVigente SinCambio(DateOnly fecha, DateOnly hoy)
    {
        ExigirDesdeHoy(fecha, hoy);
        return Cambios.Any(cambio => cambio.Fecha == fecha)
            ? (this with { Cambios = [.. Cambios.Where(cambio => cambio.Fecha != fecha)] }).Exigir(fecha, fecha, hoy)
            : throw new CambioNoEncontradoException(fecha);
    }

    /// <summary>La persona seguirá cumpliendo la ley si ese horario cambia sus días.</summary>
    /// <param name="versiones">Todas las del horario, ya cambiadas.</param>
    public void ExigirCon(Guid idHorario, IReadOnlyList<DiasDeHorario> versiones, DateOnly desde, DateOnly hoy)
    {
        var cambiado = this with
        {
            Asignaciones =
                [.. Asignaciones.Select(a => a.IdHorario == idHorario ? a with { Versiones = versiones } : a)],
        };
        foreach (var asignacion in cambiado.Asignaciones.Where(a => a.IdHorario == idHorario && LeQuedanDias(a, desde)))
        {
            cambiado.Exigir(asignacion.Desde > desde ? asignacion.Desde : desde, UltimoDia(asignacion), hoy);
        }
    }

    /// <summary>Tiene ese horario en esa fecha o lo tendrá después.</summary>
    public bool Usa(Guid idHorario, DateOnly desde) =>
        Asignaciones.Any(asignacion => asignacion.IdHorario == idHorario && LeQuedanDias(asignacion, desde));

    /// <summary>Con ese horario, alguna semana de ese año pasa del máximo.</summary>
    public bool Excede(Guid idHorario, int anio)
    {
        var (primero, ultimo) = (new DateOnly(anio, 1, 1), new DateOnly(anio, 12, 31));
        return Asignaciones.Where(asignacion => asignacion.IdHorario == idHorario).Any(asignacion =>
        {
            var desde = asignacion.Desde > primero ? asignacion.Desde : primero;
            var hasta = UltimoDia(asignacion) is { } fin && fin < ultimo ? fin : ultimo;
            return desde <= hasta
                && asignacion.Versiones.MinutosPorSemana(desde, hasta) > LimitesDeJornada.MaximoSemanal(anio);
        });
    }

    private bool LeQuedanDias(Asignacion asignacion, DateOnly desde) =>
        UltimoDia(asignacion) is not { } ultimo || ultimo >= desde;

    /// <summary>Una fija termina cuando empieza la siguiente. Null si no tiene fin.</summary>
    private DateOnly? UltimoDia(Asignacion asignacion) =>
        asignacion.Hasta
        ?? Asignaciones.Where(otra => !otra.EsTemporal && otra.Desde > asignacion.Desde)
            .Min(otra => (DateOnly?)otra.Desde)?.AddDays(-1);

    /// <summary>
    /// Revisa los días que cambian, junto a cada fecha en la que empieza o termina algo. Entre ellas se repite la misma
    /// semana, que ya se revisó al crear el horario. No cuenta las horas de otras semanas: así se puede corregir a quien
    /// quedó sobre el máximo porque la ley lo bajó.
    /// </summary>
    private HorarioVigente Exigir(DateOnly desde, DateOnly? hasta, DateOnly hoy)
    {
        var regreso = hasta?.AddDays(1);
        var fechas = FechasDeCambio().Append(desde).Append(hoy).Append(regreso ?? desde)
            .Where(fecha => fecha >= desde && (regreso is null || fecha <= regreso))
            .Distinct();
        foreach (var fecha in fechas)
        {
            // Seis días antes, por los días seguidos; trece después, para incluir una semana completa.
            LimitesDeJornada.Exigir(Entre(fecha.AddDays(-6), fecha.AddDays(13)), desde, hasta ?? DateOnly.MaxValue);
        }

        return this;
    }

    private IEnumerable<DateOnly> FechasDeCambio() =>
    [
        .. Asignaciones.Select(asignacion => asignacion.Desde),
        .. Asignaciones.Select(asignacion => asignacion.Hasta?.AddDays(1)).OfType<DateOnly>(),
        .. Asignaciones.SelectMany(asignacion => asignacion.Versiones).Select(version => version.Desde),
        .. Cambios.Select(cambio => cambio.Fecha),
        .. Cambios.Select(cambio => cambio.Fecha.AddDays(1)),
    ];

    private void ExigirInicio(DateOnly desde, DateOnly? alta, DateOnly hoy)
    {
        ExigirProgramable(desde, hoy);
        if (desde >= hoy)
        {
            return;
        }

        if (Asignaciones.Count > 0)
        {
            throw new HorarioInvalidoException("Ya tiene un horario: el nuevo empieza hoy o después");
        }

        if (alta is null || desde < alta || desde < hoy.AddYears(-MaximoAniosDeHistorial))
        {
            throw new HorarioInvalidoException("Su primer horario no puede empezar antes de su fecha de alta");
        }
    }

    private static void ExigirFinal(Asignacion asignacion, DateOnly hasta, DateOnly hoy)
    {
        ExigirProgramable(hasta, hoy);
        if (hasta < asignacion.Desde)
        {
            throw new HorarioInvalidoException("La asignación no puede terminar antes de empezar");
        }
    }

    private void ExigirSinEncimar(Asignacion nueva)
    {
        var otras = Asignaciones.Where(otra => otra.Id != nueva.Id && otra.EsTemporal == nueva.EsTemporal);
        if (nueva.EsTemporal && otras.Any(otra => otra.Desde <= nueva.Hasta && nueva.Desde <= otra.Hasta))
        {
            throw new AsignacionEncimadaException("Ya tiene un horario temporal en esas fechas");
        }

        if (!nueva.EsTemporal && otras.Any(otra => otra.Desde == nueva.Desde))
        {
            throw new AsignacionEncimadaException("Ya tiene un horario fijo que empieza ese día");
        }
    }

    private static void ExigirDesdeHoy(DateOnly fecha, DateOnly hoy)
    {
        if (fecha < hoy)
        {
            throw new HorarioInvalidoException("Solo se cambian los días desde hoy o después");
        }
    }

    private static void ExigirProgramable(DateOnly fecha, DateOnly hoy)
    {
        if (fecha > hoy.AddYears(Horario.MaximoAniosDeAnticipacion))
        {
            throw new HorarioInvalidoException(
                $"Un horario se programa con {Horario.MaximoAniosDeAnticipacion} años de anticipación como máximo");
        }
    }
}
