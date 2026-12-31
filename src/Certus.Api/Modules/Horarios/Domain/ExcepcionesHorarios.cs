namespace Certus.Api.Modules.Horarios.Domain;

public sealed class HorarioInvalidoException(string mensaje) : Exception(mensaje);

public sealed class HorarioNoEncontradoException(Guid id) : Exception($"Horario con id {id} no encontrado");

public sealed class HorarioRepetidoException(string nombre) : Exception($"Ya existe un horario llamado {nombre}");

public sealed class AsignacionEncimadaException(string mensaje) : Exception(mensaje);

public sealed class AsignacionNoEncontradaException(Guid id) : Exception($"Asignación con id {id} no encontrada");

public sealed class CambioNoEncontradoException(DateOnly fecha) : Exception(
    $"No hay un cambio de horario el {fecha:yyyy-MM-dd}");

public sealed class PersonaNoEncontradaException(Guid id) : Exception($"Empleado con id {id} no encontrado");

public sealed class HorarioPropioException() : Exception("Otra persona debe cambiar tu horario");
