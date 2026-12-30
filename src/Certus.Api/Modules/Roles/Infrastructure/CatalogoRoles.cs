using System.Text.Json;
using Certus.Api.Modules.Roles.Application;
using Certus.Api.Modules.Roles.Domain;
using Certus.Api.Shared;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Certus.Api.Modules.Roles.Infrastructure;

public sealed class CatalogoRoles(CertusDbContext db) : ICatalogoRoles
{
    public async Task<IReadOnlyList<Rol>> Listar(CancellationToken cancelacion) =>
        [.. (await db.DeRolesActivos().OrderBy(r => r.Nombre).ToListAsync(cancelacion)).Select(r => r.ARol())];

    public async Task<Rol?> Buscar(Guid id, CancellationToken cancelacion) =>
        (await db.DeRolesActivos().SingleOrDefaultAsync(r => r.Id == id, cancelacion))?.ARol();

    public async Task<Rol?> BuscarBloqueado(Guid id, CancellationToken cancelacion)
    {
        await db.Bloquear<RolCatalogoModel>(
            r => r.Id == id, fila => fila.SetProperty(r => r.Activo, r => r.Activo), cancelacion);
        return await Buscar(id, cancelacion);
    }

    public Task Crear(Rol rol, AutorDeCambio autor, CancellationToken cancelacion)
    {
        db.Add(Fila(rol, activo: true));
        return GuardarConHistorial(rol, activo: true, autor, cancelacion);
    }

    public Task Guardar(Rol rol, AutorDeCambio autor, CancellationToken cancelacion)
    {
        db.Update(Fila(rol, activo: true));
        return GuardarConHistorial(rol, activo: true, autor, cancelacion);
    }

    public Task DarDeBaja(Rol rol, AutorDeCambio autor, CancellationToken cancelacion)
    {
        db.Update(Fila(rol, activo: false));
        return GuardarConHistorial(rol, activo: false, autor, cancelacion);
    }

    public Task<bool> EstaAsignado(Guid id, CancellationToken cancelacion) =>
        db.Set<RolEmpleadoModel>().AnyAsync(r => r.IdRol == id, cancelacion);

    private static RolCatalogoModel Fila(Rol rol, bool activo) =>
        new() { Id = rol.Id, Nombre = rol.Nombre, RolBase = rol.Base, Activo = activo };

    private async Task GuardarConHistorial(Rol rol, bool activo, AutorDeCambio autor, CancellationToken cancelacion)
    {
        db.Add(new PermisosRolModel
        {
            Id = Guid.NewGuid(),
            IdRol = rol.Id,
            Nombre = rol.Nombre,
            Activo = activo,
            Permisos = JsonSerializer.Serialize(rol.Permisos.Order(StringComparer.Ordinal)),
            IdAutor = autor.IdAutor,
            Fecha = autor.Fecha,
        });
        try
        {
            await db.SaveChangesAsync(cancelacion);
        }
        catch (DbUpdateException error) when (error.InnerException is SqlException causa && causa.EsDuplicado())
        {
            throw new RolRepetidoException(rol.Nombre);
        }
    }
}
