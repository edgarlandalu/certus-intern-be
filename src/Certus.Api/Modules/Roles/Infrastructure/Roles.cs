using System.Text.Json;
using Certus.Api.Modules.Roles.Application;
using Certus.Api.Modules.Roles.Domain;
using Certus.Api.Modules.Usuarios.Infrastructure;
using Certus.Api.Shared;
using Microsoft.EntityFrameworkCore;

namespace Certus.Api.Modules.Roles.Infrastructure;

public sealed class Roles(CertusDbContext db) : IRoles
{
    public async Task<Rol?> RolDeUsuario(Guid idUsuario, CancellationToken cancelacion)
    {
        var consulta =
            from usuario in db.Set<UsuarioModel>()
            join asignado in db.Set<RolEmpleadoModel>() on usuario.IdEmpleado equals asignado.IdEmpleado
            join rol in db.Set<RolCatalogoModel>() on asignado.IdRol equals rol.Id
            where usuario.Id == idUsuario && rol.Activo
            select new
            {
                rol.RolBase,
                Permisos = db.Set<PermisosRolModel>()
                    .Where(cambio => cambio.IdRol == rol.Id)
                    .OrderByDescending(cambio => cambio.Fecha)
                    .Select(cambio => cambio.Permisos)
                    .FirstOrDefault(),
            };

        return await consulta.SingleOrDefaultAsync(cancelacion) is { } fila
            ? new Rol(fila.RolBase, fila.Permisos is null ? null : JsonSerializer.Deserialize<string[]>(fila.Permisos))
            : null;
    }
}
