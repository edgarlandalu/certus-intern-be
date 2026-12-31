using Certus.Api.Modules.Empleados.Domain;
using Certus.Api.Modules.Roles.Application;
using Certus.Api.Modules.Roles.Domain;
using Certus.Api.Modules.Usuarios.Infrastructure;
using Certus.Api.Shared;
using Microsoft.EntityFrameworkCore;

namespace Certus.Api.Modules.Roles.Infrastructure;

public sealed class RolesDeEmpleados(CertusDbContext db) : IRolesDeEmpleados
{
    public async Task<Rol?> Buscar(Guid idEmpleado, CancellationToken cancelacion)
    {
        var consulta =
            from asignado in db.Set<RolEmpleadoModel>()
            join rol in db.DeRolesActivos() on asignado.IdRol equals rol.Id
            where asignado.IdEmpleado == idEmpleado
            select rol;
        return (await consulta.SingleOrDefaultAsync(cancelacion))?.ARol();
    }

    public async Task<bool> Asignar(Guid idEmpleado, Guid idRol, CancellationToken cancelacion)
    {
        // Sin esto, dos primeras asignaciones a la vez insertarían las dos.
        var existe = await db.Bloquear<Empleado>(
            e => e.Id == idEmpleado, fila => fila.SetProperty(e => e.Estatus, e => e.Estatus), cancelacion);
        if (!existe)
        {
            return false;
        }

        var reemplazados = await db.Set<RolEmpleadoModel>().Where(r => r.IdEmpleado == idEmpleado)
            .ExecuteUpdateAsync(fila => fila.SetProperty(r => r.IdRol, idRol), cancelacion);
        if (reemplazados == 0)
        {
            db.Add(new RolEmpleadoModel { Id = Guid.NewGuid(), IdEmpleado = idEmpleado, IdRol = idRol });
            await db.SaveChangesAsync(cancelacion);
        }

        return true;
    }

    public async Task<bool> Quitar(Guid idEmpleado, Borrado borrado, CancellationToken cancelacion) =>
        await db.Set<RolEmpleadoModel>().Where(r => r.IdEmpleado == idEmpleado).Borrar(borrado, cancelacion) > 0;

    public Task<Guid?> EmpleadoDeUsuario(Guid idUsuario, CancellationToken cancelacion) =>
        db.Set<UsuarioModel>().Where(u => u.Id == idUsuario).Select(u => u.IdEmpleado).SingleOrDefaultAsync(cancelacion);
}
