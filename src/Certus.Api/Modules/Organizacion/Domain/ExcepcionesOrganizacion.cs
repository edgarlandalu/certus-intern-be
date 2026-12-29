namespace Certus.Api.Modules.Organizacion.Domain;

public sealed class DepartamentoNoEncontradoException(Guid id)
    : Exception($"Departamento con id {id} no encontrado");

public sealed class PuestoNoEncontradoException(Guid id) : Exception($"Puesto con id {id} no encontrado");

public sealed class OficinaNoEncontradaException(Guid id) : Exception($"Oficina con id {id} no encontrada");

public sealed class JefaturaNoEncontradaException(Guid id)
    : Exception($"Jefe de departamento con id {id} no encontrado");

public sealed class EmpleadoJefeNoEncontradoException(Guid id) : Exception($"Empleado con id {id} no encontrado");

public sealed class NombreRegistradoException(string registro)
    : Exception($"El nombre del {registro} ya está registrado");

public sealed class JefaturaRepetidaException()
    : Exception("Ese jefe ya tiene una jefatura vigente en el departamento");

public sealed class CatalogoEnUsoException(string registro)
    : Exception($"{registro} está en uso por empleados, perfiles o jefaturas; quítalo de ahí primero");
