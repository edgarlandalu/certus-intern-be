namespace Certus.Api.Modules.Roles.Domain;

public sealed class RolNoEncontradoException(Guid id) : Exception($"Rol con id {id} no encontrado");

public sealed class RolNoAsignadoException(Guid idEmpleado) : Exception($"El empleado {idEmpleado} no tiene rol asignado");

public sealed class EmpleadoSinRegistroException(Guid id) : Exception($"Empleado con id {id} no encontrado");

public sealed class RolRepetidoException(string nombre)
    : Exception($"El nombre «{nombre}» ya lo usa otro rol, activo o dado de baja");

public sealed class RolOriginalException() : Exception("Los roles originales no se pueden renombrar ni borrar");

public sealed class RolEnUsoException()
    : Exception("El rol está asignado a algún empleado; cámbiaselo antes de borrarlo");

public sealed class RolBaseInvalidoException() : Exception("Un rol nuevo no puede tener RH como rol base");

public sealed class PermisosInvalidosException(NombreRol rolBase, IEnumerable<string> alterados) : Exception(
    $"No se pueden dar ni quitar a un rol de tipo {rolBase}: "
    + string.Join(", ", alterados.Order(StringComparer.Ordinal)));
