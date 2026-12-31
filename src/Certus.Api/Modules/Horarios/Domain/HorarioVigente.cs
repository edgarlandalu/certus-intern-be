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

/// <summary>Qué le toca a una persona cada día: rige el cambio del día, luego la temporal y luego la última fija.</summary>
public sealed class HorarioVigente(IReadOnlyList<Asignacion> asignaciones, IReadOnlyList<CambioDeDia> cambios)
{
    public DiaDeHorario Del(DateOnly fecha)
    {
        if (cambios.FirstOrDefault(cambio => cambio.Fecha == fecha) is { } cambio)
        {
            return new(fecha, OrigenHorario.CAMBIO, cambio.Jornada);
        }

        var asignacion = asignaciones
            .Where(asignacion => asignacion.Incluye(fecha))
            .OrderByDescending(asignacion => asignacion.EsTemporal)
            .ThenByDescending(asignacion => asignacion.Desde)
            .FirstOrDefault();
        if (asignacion?.Horario.VersionDel(fecha) is not { } version)
        {
            return new(fecha, OrigenHorario.SIN_HORARIO, Jornada: null);
        }

        var origen = asignacion.EsTemporal ? OrigenHorario.TEMPORAL : OrigenHorario.FIJO;
        return new(fecha, origen, version.Dias.GetValueOrDefault(fecha.DayOfWeek));
    }

    /// <summary>Un elemento por fecha, en orden, con los dos extremos incluidos.</summary>
    public IReadOnlyList<DiaDeHorario> Entre(DateOnly desde, DateOnly hasta) =>
        [.. Enumerable.Range(0, hasta.DayNumber - desde.DayNumber + 1).Select(dia => Del(desde.AddDays(dia)))];
}
