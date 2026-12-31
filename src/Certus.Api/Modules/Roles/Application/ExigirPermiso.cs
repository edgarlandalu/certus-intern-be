using Certus.Api.Modules.Roles.Domain;

namespace Certus.Api.Modules.Roles.Application;

public sealed record RolAsignado(Guid IdEmpleado, Rol Rol);

public interface IRoles
{
    /// <summary>El rol activo del empleado ligado al usuario.</summary>
    Task<RolAsignado?> RolDeUsuario(Guid idUsuario, CancellationToken cancelacion);
}

public static class RolObligatorio
{
    public static async Task<RolAsignado> ExigirRol(
        this IRoles roles, Guid idUsuario, CancellationToken cancelacion) =>
        await roles.RolDeUsuario(idUsuario, cancelacion)
        ?? throw new AccesoDenegadoException("El empleado no tiene un rol asignado");

    public static void Exigir(this Rol rol, string permiso)
    {
        if (!rol.Tiene(permiso))
        {
            throw new AccesoDenegadoException("No tienes permiso para realizar esta acción");
        }
    }
}

public sealed class ExigirPermiso(IRoles roles)
{
    public async Task Ejecutar(Guid idUsuario, string permiso, CancellationToken cancelacion) =>
        (await roles.ExigirRol(idUsuario, cancelacion)).Rol.Exigir(permiso);
}
