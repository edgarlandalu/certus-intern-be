namespace Certus.Api.Modules.Auth.Domain;

/// <summary>El mismo mensaje en todos los casos: no revela qué correos tienen cuenta.</summary>
public sealed class CredencialesInvalidasException() : Exception("Correo o contraseña incorrectos");

public sealed class DemasiadosIntentosException() : Exception(
    "Demasiados intentos fallidos. Espera 15 minutos o pide a RH que restablezca tu contraseña");

/// <summary>Responde 403 y no 401, porque la sesión sigue vigente.</summary>
public sealed class ContrasenaIncorrectaException() : Exception("La contraseña actual no es correcta");

public sealed class ContrasenaRepetidaException() : Exception("La contraseña nueva debe ser distinta de la actual");

public sealed class CuentaInexistenteException(Guid idUsuario) : Exception($"Usuario con id {idUsuario} no encontrado");

public sealed class CuentaExistenteException(string mensaje) : Exception(mensaje);

public sealed class EmpleadoInexistenteException(Guid idEmpleado)
    : Exception($"Empleado con id {idEmpleado} no encontrado");

public sealed class EmpleadoInactivoException() : Exception(
    "El empleado no está activo; cambia su estatus a A antes de darle acceso");

public sealed class EmpleadoSinCorreoException() : Exception(
    "El empleado no tiene correo empresarial; envía el campo email");

public sealed class CorreoInvalidoException() : Exception("El correo electrónico no es válido");
