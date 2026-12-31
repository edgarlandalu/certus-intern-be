using Certus.Api.Modules.Roles.Domain;
using Certus.Api.Shared;

namespace Certus.Api.Modules.Roles.Application;

public interface IRolesDeEmpleados
{
    /// <summary>Su rol, si está activo.</summary>
    Task<Rol?> Buscar(Guid idEmpleado, CancellationToken cancelacion);

    /// <summary>Reemplaza el que tenga. Se llama dentro de una transacción.</summary>
    /// <returns>false si el empleado no existe.</returns>
    Task<bool> Asignar(Guid idEmpleado, Guid idRol, CancellationToken cancelacion);

    /// <returns>false si no tenía rol.</returns>
    Task<bool> Quitar(Guid idEmpleado, Borrado borrado, CancellationToken cancelacion);

    Task<Guid?> EmpleadoDeUsuario(Guid idUsuario, CancellationToken cancelacion);
}

public sealed class AdministrarRolDeEmpleado(
    IRoles roles,
    IRolesDeEmpleados rolesDeEmpleados,
    ICatalogoRoles catalogo,
    ProtegerUltimoRh protegerUltimoRh,
    ITransacciones transacciones,
    TimeProvider reloj)
{
    public async Task<MiRolDto> VerPropio(Guid idUsuario, CancellationToken cancelacion)
    {
        if (await roles.RolDeUsuario(idUsuario, cancelacion) is var (idEmpleado, rol))
        {
            return new MiRolDto(idEmpleado, rol.Id, rol.Nombre, rol.Base, PermisosRolDto.De(rol).Permisos);
        }

        var sinRol = await rolesDeEmpleados.EmpleadoDeUsuario(idUsuario, cancelacion)
            ?? throw new AccesoDenegadoException("El usuario no está vinculado a un empleado");
        return new MiRolDto(sinRol, IdRol: null, Nombre: null, Rol: null, Permisos: []);
    }

    /// <summary>El propio lo ve cualquiera; el de otros, quien administra los roles.</summary>
    public async Task<RolEmpleadoDto> Ver(Guid idEmpleado, RolAsignado solicitante, CancellationToken cancelacion)
    {
        if (idEmpleado != solicitante.IdEmpleado)
        {
            solicitante.Rol.Exigir(Permiso.RolesAdministrar);
        }

        var rol = await rolesDeEmpleados.Buscar(idEmpleado, cancelacion)
            ?? throw new RolNoAsignadoException(idEmpleado);
        return RolEmpleadoDto.De(idEmpleado, rol);
    }

    public async Task<RolEmpleadoDto> Asignar(Guid idEmpleado, Guid idRol, CancellationToken cancelacion)
    {
        RolEmpleadoDto? asignado = null;
        await transacciones.Ejecutar(
            async () =>
            {
                var solicitado = await catalogo.Buscar(idRol, cancelacion) ?? throw new RolNoEncontradoException(idRol);
                if (solicitado.Base != NombreRol.RH)
                {
                    await protegerUltimoRh.Ejecutar(idEmpleado, cancelacion);
                }

                // Después de las filas de RH: en otro orden, dos peticiones podrían esperarse entre sí.
                var rol = await catalogo.ExigirBloqueado(idRol, cancelacion);

                if (!await rolesDeEmpleados.Asignar(idEmpleado, idRol, cancelacion))
                {
                    throw new EmpleadoSinRegistroException(idEmpleado);
                }

                asignado = RolEmpleadoDto.De(idEmpleado, rol);
            },
            cancelacion);
        return asignado!;
    }

    public Task Quitar(Guid idEmpleado, Guid idAutor, CancellationToken cancelacion) =>
        transacciones.Ejecutar(
            async () =>
            {
                await protegerUltimoRh.Ejecutar(idEmpleado, cancelacion);
                if (!await rolesDeEmpleados.Quitar(idEmpleado, new Borrado(idAutor, reloj.GetUtcNow()), cancelacion))
                {
                    throw new RolNoAsignadoException(idEmpleado);
                }
            },
            cancelacion);
}
