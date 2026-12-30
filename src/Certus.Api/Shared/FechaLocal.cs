namespace Certus.Api.Shared;

/// <summary>El día en la empresa. Los momentos se guardan en UTC, pero por la noche allí ya es el día siguiente.</summary>
public static class FechaLocal
{
    private static readonly TimeZoneInfo Zona = TimeZoneInfo.FindSystemTimeZoneById("America/Tijuana");

    public static DateOnly Hoy(this TimeProvider reloj) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(reloj.GetUtcNow(), Zona).DateTime);
}
