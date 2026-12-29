using Certus.Api.Modules.Calendario.Domain;
using Certus.Api.Shared;

namespace Certus.Api.Modules.Calendario.Application;

/// <param name="Id">Null en descansos de ley y cumpleaños: se calculan y no se pueden editar.</param>
public sealed record FechaCalendarioDto(
    Guid? Id, string Titulo, DateOnly Fecha, TipoFecha Tipo, string? Descripcion = null)
{
    public static FechaCalendarioDto De(FechaCalendario fecha) =>
        new(fecha.Id, fecha.Titulo, fecha.Fecha, fecha.Tipo, fecha.Descripcion);
}

public sealed record DatosFecha(string Titulo, DateOnly Fecha, TipoFecha Tipo, string? Descripcion = null);

/// <summary>Null significa «no se envió».</summary>
public sealed record CambiosFecha(string? Titulo, DateOnly? Fecha, TipoFecha? Tipo, Campo<string?>? Descripcion);
