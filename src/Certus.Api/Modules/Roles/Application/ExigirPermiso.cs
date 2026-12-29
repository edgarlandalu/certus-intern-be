using Certus.Api.Modules.Roles.Domain;

namespace Certus.Api.Modules.Roles.Application;

public interface IRoles
{
    /// <summary>El rol activo del empleado ligado al usuario.</summary>
    Task<Rol?> RolDeUsuario(Guid idUsuario, CancellationToken cancelacion);
}

public sealed class ExigirPermiso(IRoles roles)
{
    public async Task Ejecutar(Guid idUsuario, string permiso, CancellationToken cancelacion)
    {
        var rol = await roles.RolDeUsuario(idUsuario, cancelacion)
            ?? throw new AccesoDenegadoException("El empleado no tiene un rol asignado");
        if (!rol.Tiene(permiso))
        {
            throw new AccesoDenegadoException("No tienes permiso para realizar esta acción");
        }
    }
}
