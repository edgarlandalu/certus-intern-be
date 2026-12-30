using Certus.Api.Shared;

namespace Certus.Api.Modules.Calendario.Domain;

/// <summary>Los nombres son los valores guardados en la base y los que usa la API.</summary>
public enum TipoFecha
{
    DESCANSO_OFICIAL,
    EVENTO_INTERNO,
    CUMPLEANOS,
}

/// <summary>Fecha registrada por RH.</summary>
public sealed record FechaCalendario(Guid Id, string Titulo, DateOnly Fecha, TipoFecha Tipo, string? Descripcion)
    : IRegistro
{
    public TipoFecha Tipo { get; init => field = Registrable(value); } = Registrable(Tipo);

    private static TipoFecha Registrable(TipoFecha tipo) =>
        tipo != TipoFecha.CUMPLEANOS
            ? tipo
            : throw new FechaCalendarioInvalidaException(
                "Los cumpleaños se toman de la fecha de nacimiento del empleado");
}
