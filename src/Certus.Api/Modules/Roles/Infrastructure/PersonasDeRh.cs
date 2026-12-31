using Certus.Api.Modules.Auth.Infrastructure;
using Certus.Api.Modules.Roles.Application;
using Certus.Api.Modules.Roles.Domain;
using Certus.Api.Shared;
using Microsoft.EntityFrameworkCore;

namespace Certus.Api.Modules.Roles.Infrastructure;

public sealed class PersonasDeRh(CertusDbContext db) : IPersonasDeRh
{
    public async Task<IReadOnlyCollection<Guid>> ConAccesoBloqueadas(CancellationToken cancelacion)
    {
        // Sin esto, las dos últimas personas de RH podrían quitarse el acceso a la vez.
        await db.Bloquear<RolCatalogoModel>(
            r => r.RolBase == NombreRol.RH, fila => fila.SetProperty(r => r.Activo, r => r.Activo), cancelacion);

        var conAcceso =
            from usuario in db.UsuariosConAcceso()
            join asignado in db.Set<RolEmpleadoModel>() on usuario.IdEmpleado equals asignado.IdEmpleado
            join rol in db.Set<RolCatalogoModel>() on asignado.IdRol equals rol.Id
            where usuario.PasswordHash != null
                && rol.RolBase == NombreRol.RH
                && rol.Activo
            select asignado.IdEmpleado;
        return await conAcceso.Distinct().ToListAsync(cancelacion);
    }
}
