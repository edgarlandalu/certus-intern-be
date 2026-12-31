using System.Globalization;

namespace Certus.Api.Modules.Vacaciones.Domain;

public enum PeriodoTope
{
    ANUAL,
    SEMESTRAL,
}

/// <summary>Aplica desde su año hasta que otro posterior lo reemplace. Null: sin tope.</summary>
public sealed record TopePermiso(int Anio, PeriodoTope Periodo, int? DiasPorPeriodo, int? DiasPorSolicitud)
{
    /// <summary>Primer y último día del periodo que contiene la fecha.</summary>
    public (DateOnly Desde, DateOnly Hasta) Rango(DateOnly fecha)
    {
        var (primerMes, ultimoMes) = (Periodo, fecha.Month) switch
        {
            (PeriodoTope.ANUAL, _) => (1, 12),
            (_, <= 6) => (1, 6),
            _ => (7, 12),
        };
        return (
            new DateOnly(fecha.Year, primerMes, 1),
            new DateOnly(fecha.Year, ultimoMes, DateTime.DaysInMonth(fecha.Year, ultimoMes)));
    }
}

/// <param name="Usados">Días pendientes y aprobados del periodo.</param>
/// <param name="Disponibles">Nunca negativos: RH puede bajar el tope después de usarse.</param>
public sealed record UsoDelTope(DateOnly Desde, DateOnly Hasta, int Usados, int Disponibles);

public sealed record MotivoPermiso
{
    public required Guid Id { get; init; }
    public required string Nombre { get; init; }

    /// <summary>No se puede cambiar después.</summary>
    public required bool ConGoce { get; init; }

    public bool Activo { get; init; } = true;
    // Una lista y no [], porque EF agrega aquí los topes que lee.
    public IReadOnlyList<TopePermiso> Topes { get; init; } = new List<TopePermiso>();

    public TopePermiso? TopeVigente(int anio) => Topes.Where(tope => tope.Anio <= anio).MaxBy(tope => tope.Anio);

    /// <returns>null si no hay tope por periodo en esa fecha.</returns>
    public UsoDelTope? Uso(DateOnly fecha, IEnumerable<Solicitud> solicitudes)
    {
        if (TopeVigente(fecha.Year) is not { DiasPorPeriodo: { } maximo } tope)
        {
            return null;
        }

        var (desde, hasta) = tope.Rango(fecha);
        var usados = solicitudes
            .Where(s => s.IdMotivo == Id && s.OcupaFechas && s.FechaInicio >= desde && s.FechaInicio <= hasta)
            .Sum(s => s.Dias);
        return new UsoDelTope(desde, hasta, usados, Math.Max(maximo - usados, 0));
    }

    /// <summary>Cuenta la fecha del permiso, no el día en que se pide.</summary>
    public void ExigirTope(PeriodoSolicitado periodo, int dias, IEnumerable<Solicitud> solicitudes)
    {
        if (TopeVigente(periodo.Inicio.Year)?.DiasPorSolicitud is { } maximo && dias > maximo)
        {
            throw new LimitePermisoException($"{Nombre} permite máximo {maximo} días por solicitud");
        }

        if (Uso(periodo.Inicio, solicitudes) is not { } uso)
        {
            return;
        }

        if (periodo.Fin > uso.Hasta)
        {
            throw new VacacionesInvalidasException(
                $"El permiso cruza dos periodos; el primero termina el {Texto(uso.Hasta)}. "
                + "Haz una solicitud por cada uno");
        }

        if (dias > uso.Disponibles)
        {
            throw new LimitePermisoException(
                $"{Nombre}: se solicitan {dias} días y hay {uso.Disponibles} días disponibles "
                + $"del {Texto(uso.Desde)} al {Texto(uso.Hasta)}");
        }
    }

    private static string Texto(DateOnly fecha) => fecha.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
}
