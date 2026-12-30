using Certus.Api.Modules.Empleados.Domain;
using Certus.Api.Modules.Roles.Application;
using Certus.Api.Modules.Roles.Domain;
using Certus.Api.Modules.Usuarios.Infrastructure;
using Certus.Api.Shared;
using Microsoft.EntityFrameworkCore;

namespace Certus.Api.Modules.Roles.Infrastructure;

public sealed class PersonasDeRh(CertusDbContext db) : IPersonasDeRh
{
    public async Task<IReadOnlyCollection<Guid>> ConAccesoBloqueadas(CancellationToken cancelacion)
    {
        if (db.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException("Sin una transacción, el bloqueo se libera antes de guardar");
        }

        // Python bloquea las mismas filas: reescribirlas con su valor hace esperar a ambos backends. Sin esto, las
        // dos últimas personas de RH podrían quitarse el acceso a la vez.
        await db.Set<RolCatalogoModel>()
            .Where(r => r.RolBase == NombreRol.RH)
            .ExecuteUpdateAsync(fila => fila.SetProperty(r => r.Activo, r => r.Activo), cancelacion);

        // Quién puede entrar debe coincidir con Sesiones.
        var conAcceso =
            from empleado in db.Set<Empleado>()
            join usuario in db.Set<UsuarioModel>() on empleado.Id equals usuario.IdEmpleado
            join asignado in db.Set<RolEmpleadoModel>() on empleado.Id equals asignado.IdEmpleado
            join rol in db.Set<RolCatalogoModel>() on asignado.IdRol equals rol.Id
            where empleado.Estatus == Empleado.Activo
                && (usuario.Estatus == null || usuario.Estatus == Empleado.Activo)
                && usuario.PasswordHash != null
                && rol.RolBase == NombreRol.RH
                && rol.Activo
            select empleado.Id;
        return await conAcceso.Distinct().ToListAsync(cancelacion);
    }
}
