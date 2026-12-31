namespace Certus.Api.Modules.Horarios.Domain;

public sealed class HorarioInvalidoException(string mensaje) : Exception(mensaje);

public sealed class HorarioNoEncontradoException(Guid id) : Exception($"Horario con id {id} no encontrado");

public sealed class HorarioRepetidoException(string nombre) : Exception($"Ya existe un horario llamado {nombre}");
