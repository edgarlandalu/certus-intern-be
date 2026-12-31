namespace Certus.Api.Modules.Horarios.Domain;

/// <summary>La API y la base numeran los días de 1 (lunes) a 7 (domingo); en .NET el domingo es 0.</summary>
public static class DiaDeLaSemana
{
    public static DayOfWeek De(int numero) => (DayOfWeek)(numero % 7);

    public static int Numero(this DayOfWeek dia) => dia is DayOfWeek.Sunday ? 7 : (int)dia;

    /// <summary>El lunes de su semana.</summary>
    public static DateOnly Lunes(this DateOnly fecha) => fecha.AddDays(1 - fecha.DayOfWeek.Numero());
}
