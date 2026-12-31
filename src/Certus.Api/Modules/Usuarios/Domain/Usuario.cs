namespace Certus.Api.Modules.Usuarios.Domain;

/// <summary>Cuenta de acceso. Los datos personales están en empleados.</summary>
public sealed record Usuario
{
    public required Guid Id { get; init; }
    public required string Email { get; init; }

    /// <summary>Null en las cuentas antiguas sin vincular.</summary>
    public Guid? IdEmpleado { get; init; }
}

public sealed class UsuarioNoEncontradoException(Guid id) : Exception($"Usuario con id {id} no encontrado");

public sealed class CorreoRegistradoException() : Exception("El correo electrónico ya está registrado");
