using Certus.Api.Modules.Auth.Domain;

namespace Certus.Api.Modules.Auth.Application;

public sealed record EmpleadoParaAcceso(Guid Id, string? CorreoEmpresarial, bool Activo);

public sealed record AccesoDto(Guid IdUsuario, string Email);

/// <summary>Lo que necesita de empleados quien les da acceso.</summary>
public interface IEmpleadosParaAcceso
{
    Task<EmpleadoParaAcceso?> Buscar(Guid idEmpleado, CancellationToken cancelacion);
}

public interface IAltaDeCuentas
{
    Task<bool> EmpleadoTieneCuenta(Guid idEmpleado, CancellationToken cancelacion);

    Task<bool> CorreoRegistrado(string correo, CancellationToken cancelacion);

    /// <summary>Crea la cuenta con una contraseña definida por RH, que la persona debe cambiar.</summary>
    /// <exception cref="CuentaExistenteException">Otra petición ocupó antes el correo o el empleado.</exception>
    Task Crear(Guid idUsuario, Guid idEmpleado, string correo, string hash, CancellationToken cancelacion);
}

/// <summary>Única forma de crear una cuenta: una por empleado, ya con su contraseña.</summary>
public sealed class DarAcceso(IAltaDeCuentas cuentas, IEmpleadosParaAcceso empleados)
{
    /// <param name="email">Si falta, se usa el correo empresarial del empleado.</param>
    public async Task<AccesoDto> Ejecutar(
        Guid idEmpleado, string? email, string contrasena, CancellationToken cancelacion)
    {
        var empleado = await empleados.Buscar(idEmpleado, cancelacion)
            ?? throw new EmpleadoInexistenteException(idEmpleado);
        if (!empleado.Activo)
        {
            throw new EmpleadoInactivoException();
        }

        if (await cuentas.EmpleadoTieneCuenta(idEmpleado, cancelacion))
        {
            throw new CuentaExistenteException("El empleado ya tiene acceso");
        }

        var origen = email ?? empleado.CorreoEmpresarial;
        if (string.IsNullOrEmpty(origen))
        {
            throw new EmpleadoSinCorreoException();
        }

        var correo = CorreoDeAcceso.Normalizar(origen);
        if (await cuentas.CorreoRegistrado(correo, cancelacion))
        {
            throw new CuentaExistenteException("Ya existe un usuario con ese correo");
        }

        var idUsuario = Guid.NewGuid();
        await cuentas.Crear(idUsuario, idEmpleado, correo, Contrasena.Cifrar(contrasena), cancelacion);
        return new AccesoDto(idUsuario, correo);
    }
}
