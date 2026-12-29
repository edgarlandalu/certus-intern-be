namespace Certus.Api.Modules.Calendario.Domain;

public static class FechasCalculadas
{
    /// <summary>
    /// Descansos obligatorios del art. 74 de la LFT. Los de elecciones los fija la ley cada vez: los agrega RH.
    /// </summary>
    public static IEnumerable<(DateOnly Fecha, string Titulo)> DescansosOficiales(int anio)
    {
        yield return (new DateOnly(anio, 1, 1), "Año Nuevo");
        yield return (LunesDelMes(anio, 2, 1), "Día de la Constitución");
        yield return (LunesDelMes(anio, 3, 3), "Natalicio de Benito Juárez");
        yield return (new DateOnly(anio, 5, 1), "Día del Trabajo");
        yield return (new DateOnly(anio, 9, 16), "Día de la Independencia");
        yield return (LunesDelMes(anio, 11, 3), "Día de la Revolución");
        yield return (new DateOnly(anio, 12, 25), "Navidad");
        if (anio % 6 == 2024 % 6)
        {
            yield return (new DateOnly(anio, 10, 1), "Transmisión del Poder Ejecutivo Federal");
        }
    }

    /// <summary>El 29 de febrero pasa al 28 en los años no bisiestos.</summary>
    public static DateOnly Cumpleanos(DateOnly nacimiento, int anio) =>
        new(anio, nacimiento.Month, Math.Min(nacimiento.Day, DateTime.DaysInMonth(anio, nacimiento.Month)));

    private static DateOnly LunesDelMes(int anio, int mes, int ordinal)
    {
        var primero = new DateOnly(anio, mes, 1);
        var diasHastaElLunes = ((int)DayOfWeek.Monday - (int)primero.DayOfWeek + 7) % 7;
        return primero.AddDays(diasHastaElLunes + 7 * (ordinal - 1));
    }
}
