using Certus.Api.Modules.Calendario.Domain;

namespace Certus.Api.Modules.Calendario.Application;

/// <summary>Descansos de ley, fechas registradas por RH y cumpleaños, ordenados por fecha.</summary>
public sealed class ConsultarCalendario(IFechasCalendario fechas, IColaboradores colaboradores)
{
    private const int MaximoDias = 366;

    public async Task<IReadOnlyList<FechaCalendarioDto>> Ejecutar(
        DateOnly desde, DateOnly hasta, CancellationToken cancelacion)
    {
        if (hasta < desde)
        {
            throw new FechaCalendarioInvalidaException("La fecha final no puede ser anterior a la inicial");
        }

        if (hasta.DayNumber - desde.DayNumber >= MaximoDias)
        {
            throw new FechaCalendarioInvalidaException($"El rango máximo es de {MaximoDias} días");
        }

        var anios = Enumerable.Range(desde.Year, hasta.Year - desde.Year + 1).ToArray();
        var descansos = anios
            .SelectMany(FechasCalculadas.DescansosOficiales)
            .Select(d => new FechaCalendarioDto(null, d.Titulo, d.Fecha, TipoFecha.DESCANSO_OFICIAL));
        var cumpleanos =
            from colaborador in await colaboradores.ActivosConNacimiento(cancelacion)
            from anio in anios
            select new FechaCalendarioDto(
                null,
                $"Cumpleaños de {colaborador.Nombre}",
                FechasCalculadas.Cumpleanos(colaborador.FechaNacimiento, anio),
                TipoFecha.CUMPLEANOS);
        var registradas = await fechas.Entre(desde, hasta, cancelacion);

        return descansos
            .Concat(cumpleanos)
            .Where(f => f.Fecha >= desde && f.Fecha <= hasta)
            .Concat(registradas.Select(FechaCalendarioDto.De))
            .OrderBy(f => f.Fecha)
            .ThenBy(f => f.Titulo, StringComparer.Ordinal)
            .ToList();
    }
}
