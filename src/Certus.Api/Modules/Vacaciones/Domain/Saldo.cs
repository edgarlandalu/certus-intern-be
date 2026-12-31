namespace Certus.Api.Modules.Vacaciones.Domain;

public enum TipoMovimiento
{
    DISFRUTE,
    CANCELACION,
    AJUSTE,
}

/// <summary>Cambio del saldo de un año de servicio.</summary>
/// <param name="Dias">Negativo si los consume.</param>
public sealed record Movimiento(
    Guid Id,
    Guid IdEmpleado,
    int AnioServicio,
    int Dias,
    TipoMovimiento Tipo,
    DateTimeOffset Fecha,
    Guid? IdSolicitud = null,
    string? Motivo = null)
{
    public Movimiento Devolver(DateTimeOffset ahora) =>
        this with { Id = Guid.NewGuid(), Dias = -Dias, Tipo = TipoMovimiento.CANCELACION, Fecha = ahora };
}

/// <summary>No se guarda: se calcula de la antigüedad, los movimientos y las solicitudes.</summary>
/// <param name="PorAnio">Días restantes de cada año de servicio cumplido.</param>
/// <param name="Apartados">Días de las vacaciones pendientes.</param>
public sealed record Saldo(int AniosServicio, IReadOnlyDictionary<int, int> PorAnio, int Apartados)
{
    /// <summary>Sin restar los apartados.</summary>
    public int Restantes => PorAnio.Values.Sum();

    public int Disponibles => Restantes - Apartados;

    public static Saldo Calcular(
        DateOnly alta, DateOnly hoy, IEnumerable<Movimiento> movimientos, IEnumerable<Solicitud> solicitudes)
    {
        var anios = AniosCumplidos(alta, hoy);
        var porAnio = new SortedDictionary<int, int>(
            Enumerable.Range(1, anios).ToDictionary(anio => anio, DiasPorAnio));
        foreach (var movimiento in movimientos)
        {
            // Puede faltar el año si RH corrigió el alta después de registrar el movimiento.
            porAnio[movimiento.AnioServicio] = porAnio.GetValueOrDefault(movimiento.AnioServicio) + movimiento.Dias;
        }

        var apartados = solicitudes
            .Where(s => s.Estatus is EstatusSolicitud.PENDIENTE && !s.EsPermiso)
            .Sum(s => s.Dias);
        return new Saldo(anios, porAnio, apartados);
    }

    /// <summary>Toma los días del año más antiguo primero.</summary>
    public IReadOnlyList<(int Anio, int Dias)> Repartir(int dias)
    {
        if (Restantes < dias)
        {
            throw new SaldoInsuficienteException(dias, Restantes);
        }

        var reparto = new List<(int, int)>();
        foreach (var (anio, restantes) in PorAnio.OrderBy(par => par.Key))
        {
            var tomados = Math.Min(restantes, dias);
            if (tomados > 0)
            {
                reparto.Add((anio, tomados));
                dias -= tomados;
            }
        }

        return reparto;
    }

    public static int AniosCumplidos(DateOnly alta, DateOnly hoy)
    {
        var yaCumplio = (hoy.Month, hoy.Day).CompareTo((alta.Month, alta.Day)) >= 0;
        return Math.Max(hoy.Year - alta.Year - (yaCumplio ? 0 : 1), 0);
    }

    /// <summary>Mínimo del art. 76 de la LFT por cada año de servicio cumplido.</summary>
    public static int DiasPorAnio(int anioServicio) =>
        anioServicio <= 5 ? 10 + (2 * anioServicio) : 20 + (2 * ((anioServicio - 1) / 5));
}
