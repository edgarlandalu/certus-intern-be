using Certus.Api.Modules.Roles.Application;
using Certus.Api.Modules.Usuarios.Infrastructure;
using Certus.Api.Shared;
using Microsoft.EntityFrameworkCore;

namespace Certus.Api.Modules.Roles.Infrastructure;

public sealed class Roles(CertusDbContext db) : IRoles
{
    // Dura una petición, porque el servicio es Scoped: la siguiente vuelve a leer la base y aplica cualquier cambio.
    private readonly Dictionary<Guid, RolAsignado?> _leidos = [];

    public async Task<RolAsignado?> RolDeUsuario(Guid idUsuario, CancellationToken cancelacion)
    {
        if (!_leidos.TryGetValue(idUsuario, out var rol))
        {
            _leidos[idUsuario] = rol = await Leer(idUsuario, cancelacion);
        }

        return rol;
    }

    private async Task<RolAsignado?> Leer(Guid idUsuario, CancellationToken cancelacion)
    {
        var consulta =
            from usuario in db.Set<UsuarioModel>()
            join asignado in db.Set<RolEmpleadoModel>() on usuario.IdEmpleado equals asignado.IdEmpleado
            join rol in db.DeRolesActivos() on asignado.IdRol equals rol.Id
            where usuario.Id == idUsuario
            select new { asignado.IdEmpleado, Rol = rol };

        return await consulta.SingleOrDefaultAsync(cancelacion) is { } fila
            ? new RolAsignado(fila.IdEmpleado, fila.Rol.ARol())
            : null;
    }
}
