using System.Text.Json;
using Certus.Api.Modules.Roles.Domain;
using Certus.Api.Shared;
using Microsoft.EntityFrameworkCore;

namespace Certus.Api.Modules.Roles.Infrastructure;

public sealed class RolActivo
{
    public Guid Id { get; init; }
    public required string Nombre { get; init; }
    public NombreRol Base { get; init; }

    /// <summary>Los que guardó RH, en JSON, o null si nunca se editó el rol.</summary>
    public string? Permisos { get; init; }

    public Rol ARol() => new(Id, Nombre, Base, Permisos is null ? Permiso.Iniciales(Base) : Vigentes(Permisos));

    // Un permiso guardado que ya no existe en el código se ignora.
    private static HashSet<string> Vigentes(string guardados) =>
        [.. JsonSerializer.Deserialize<string[]>(guardados)!.Intersect(Permiso.Todos)];
}

public static class RolesActivos
{
    public static IQueryable<RolActivo> DeRolesActivos(this CertusDbContext db) =>
        from rol in db.Set<RolCatalogoModel>()
        where rol.Activo
        select new RolActivo
        {
            Id = rol.Id,
            Nombre = rol.Nombre,
            Base = rol.RolBase,
            Permisos = db.Set<PermisosRolModel>()
                .Where(cambio => cambio.IdRol == rol.Id)
                .OrderByDescending(cambio => cambio.Fecha)
                .Select(cambio => cambio.Permisos)
                .FirstOrDefault(),
        };
}
