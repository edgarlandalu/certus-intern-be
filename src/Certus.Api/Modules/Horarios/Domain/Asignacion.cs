namespace Certus.Api.Modules.Horarios.Domain;

/// <summary>Horario de una persona desde una fecha.</summary>
/// <param name="Versiones">Las del horario.</param>
/// <param name="Hasta">Último día, incluido. Null si es fija: rige hasta que otra fija la sustituye.</param>
public sealed record Asignacion(
    Guid Id, Guid IdHorario, IReadOnlyList<DiasDeHorario> Versiones, DateOnly Desde, DateOnly? Hasta)
{
    public bool EsTemporal => Hasta is not null;

    public bool Incluye(DateOnly fecha) => Desde <= fecha && (Hasta is null || fecha <= Hasta);
}

/// <summary>Cambio de un solo día de una persona.</summary>
/// <param name="Jornada">Null si descansa.</param>
public sealed record CambioDeDia(DateOnly Fecha, Jornada? Jornada);
