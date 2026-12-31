namespace Certus.Api.Modules.Empleados.Domain;

/// <summary>También para quien está fuera del alcance: no se revela que existe.</summary>
public sealed class EmpleadoNoEncontradoException(Guid id) : Exception($"Empleado con id {id} no encontrado");

public sealed class EmpleadoFueraDeAlcanceException()
    : Exception("Solo puedes modificar a otros empleados de los departamentos a tu cargo");

/// <summary>Puede editar al empleado, pero no ese campo.</summary>
public sealed class CambioReservadoException(string mensaje) : Exception(mensaje);

public sealed class CodigoRepetidoException() : Exception("El código de empleado ya está asignado");

public sealed class EmpleadoReferenciaInexistenteException()
    : Exception("El departamento, puesto, oficina o perfil indicado no existe");

public sealed class EmpleadoConHistorialException(Guid id) : Exception(
    $"El empleado {id} tiene historial de vacaciones o jefaturas; regístralo como baja en lugar de borrarlo");
