namespace Certus.Api.Modules.Calendario.Domain;

public sealed class FechaCalendarioInvalidaException(string mensaje) : Exception(mensaje);

public sealed class FechaCalendarioNoEncontradaException(Guid id)
    : Exception($"Fecha de calendario con id {id} no encontrada");
