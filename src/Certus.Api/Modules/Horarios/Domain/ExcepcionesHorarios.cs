namespace Certus.Api.Modules.Horarios.Domain;

public sealed class HorarioInvalidoException(string mensaje) : Exception(mensaje);
