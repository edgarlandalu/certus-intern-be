namespace Certus.Api.Modules.Vacaciones.Domain;

/// <summary>Primer y último día, ambos inclusive.</summary>
public sealed record PeriodoSolicitado(DateOnly Inicio, DateOnly Fin)
{
    // Los días se cuentan uno por uno: un rango de siglos ocuparía al servidor.
    private const int MaximoDias = 366;
    private const int DiasParaRegistrarPermiso = 30;

    public void ExigirRango()
    {
        if (Fin < Inicio)
        {
            throw new VacacionesInvalidasException("La fecha final no puede ser anterior a la inicial");
        }

        if (Fin.DayNumber - Inicio.DayNumber >= MaximoDias)
        {
            throw new VacacionesInvalidasException($"El rango máximo es de {MaximoDias} días");
        }
    }

    public void Validar(DateOnly hoy, bool esPermiso)
    {
        ExigirRango();
        if (esPermiso && Inicio < hoy.AddDays(-DiasParaRegistrarPermiso))
        {
            throw new VacacionesInvalidasException(
                $"Un permiso se registra máximo {DiasParaRegistrarPermiso} días después");
        }

        if (!esPermiso && Inicio < hoy)
        {
            throw new VacacionesInvalidasException("Las vacaciones no pueden empezar en una fecha pasada");
        }
    }

    /// <summary>Los días que trabaja la persona, sin los descansos oficiales.</summary>
    /// <param name="trabaja">Según su horario. Una fecha que no aparece se cuenta de lunes a sábado.</param>
    public int ContarLaborables(IReadOnlySet<DateOnly> descansos, IReadOnlyDictionary<DateOnly, bool> trabaja) =>
        Enumerable.Range(0, Fin.DayNumber - Inicio.DayNumber + 1)
            .Select(Inicio.AddDays)
            .Count(fecha => trabaja.GetValueOrDefault(fecha, fecha.DayOfWeek is not DayOfWeek.Sunday)
                && !descansos.Contains(fecha));
}
