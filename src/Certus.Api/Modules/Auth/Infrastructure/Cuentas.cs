using System.Linq.Expressions;
using Certus.Api.Modules.Auth.Application;
using Certus.Api.Modules.Auth.Domain;
using Certus.Api.Modules.Empleados.Domain;
using Certus.Api.Modules.Usuarios.Infrastructure;
using Certus.Api.Shared;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Certus.Api.Modules.Auth.Infrastructure;

public sealed class Cuentas(CertusDbContext db) : ICuentas, ICuentasRestablecibles, IAltaDeCuentas
{
    private DbSet<UsuarioModel> Usuarios => db.Set<UsuarioModel>();

    public Task<Cuenta?> BuscarPorCorreo(string correo, CancellationToken cancelacion) =>
        Buscar(usuario => usuario.Email == correo, cancelacion);

    public Task<Cuenta?> Buscar(Guid idUsuario, CancellationToken cancelacion) =>
        Buscar(usuario => usuario.Id == idUsuario, cancelacion);

    public async Task<bool> SustituirHash(
        Guid idUsuario, string verificado, string nuevo, bool debeCambiarla, CancellationToken cancelacion) =>
        await Usuarios
            .Where(usuario => usuario.Id == idUsuario && usuario.PasswordHash == verificado)
            .ExecuteUpdateAsync(
                cambios => cambios
                    .SetProperty(usuario => usuario.PasswordHash, nuevo)
                    .SetProperty(usuario => usuario.UsuarioNuevo, debeCambiarla),
                cancelacion) > 0;

    public Task<string?> BuscarCorreo(Guid idUsuario, CancellationToken cancelacion) =>
        Usuarios.Where(usuario => usuario.Id == idUsuario)
            .Select(usuario => usuario.Email)
            .SingleOrDefaultAsync(cancelacion);

    public async Task<bool> Restablecer(Guid idUsuario, string hash, CancellationToken cancelacion) =>
        await Usuarios.Where(usuario => usuario.Id == idUsuario)
            .ExecuteUpdateAsync(
                cambios => cambios
                    .SetProperty(usuario => usuario.PasswordHash, hash)
                    .SetProperty(usuario => usuario.UsuarioNuevo, true),
                cancelacion) > 0;

    public Task<bool> EmpleadoTieneCuenta(Guid idEmpleado, CancellationToken cancelacion) =>
        Usuarios.AnyAsync(usuario => usuario.IdEmpleado == idEmpleado, cancelacion);

    public Task<bool> CorreoRegistrado(string correo, CancellationToken cancelacion) =>
        Usuarios.AnyAsync(usuario => usuario.Email == correo, cancelacion);

    public async Task Crear(
        Guid idUsuario, Guid idEmpleado, string correo, string hash, CancellationToken cancelacion)
    {
        Usuarios.Add(new UsuarioModel
        {
            Id = idUsuario,
            Email = correo,
            IdEmpleado = idEmpleado,
            PasswordHash = hash,
            UsuarioNuevo = true,
        });
        try
        {
            await db.SaveChangesAsync(cancelacion);
        }
        catch (DbUpdateException error) when (
            error.InnerException is SqlException causa && (causa.EsDuplicado() || causa.EsDeReferencia()))
        {
            throw new CuentaExistenteException("El empleado ya tiene acceso o el correo ya existe");
        }
    }

    private Task<Cuenta?> Buscar(Expression<Func<UsuarioModel, bool>> condicion, CancellationToken cancelacion) =>
        Usuarios.Where(condicion)
            .Where(usuario => usuario.PasswordHash != null)
            .Select(usuario => new Cuenta(
                usuario.Id,
                usuario.PasswordHash!,
                usuario.UsuarioNuevo == true,
                db.UsuariosConAcceso().Any(activo => activo.Id == usuario.Id)))
            .SingleOrDefaultAsync(cancelacion);
}

public static class Acceso
{
    /// <summary>Las cuentas creadas por la API tienen estatus nulo, que cuenta como activo.</summary>
    public static IQueryable<UsuarioModel> UsuariosConAcceso(this CertusDbContext db) =>
        db.Set<UsuarioModel>().Where(usuario =>
            (usuario.Estatus == null || usuario.Estatus == Empleado.Activo)
            && db.Set<Empleado>().Any(empleado =>
                empleado.Id == usuario.IdEmpleado && empleado.Estatus == Empleado.Activo));
}
