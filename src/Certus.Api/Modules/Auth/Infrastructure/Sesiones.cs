using Certus.Api.Modules.Auth.Application;
using Certus.Api.Modules.Empleados.Infrastructure;
using Certus.Api.Modules.Usuarios.Infrastructure;
using Certus.Api.Shared;
using Microsoft.EntityFrameworkCore;

namespace Certus.Api.Modules.Auth.Infrastructure;

public sealed class Sesiones(CertusDbContext db) : ISesiones
{
    // Las cuentas creadas por la API tienen estatus nulo, que cuenta como activo.
    public Task<SesionGuardada?> Buscar(string hashToken, CancellationToken cancelacion) =>
        db.Set<SesionModel>()
            .Where(sesion => sesion.TokenHash == hashToken)
            .Select(sesion => new SesionGuardada(
                sesion.IdUsuario,
                sesion.Vencimiento,
                db.Set<UsuarioModel>().Any(usuario =>
                    usuario.Id == sesion.IdUsuario
                    && (usuario.Estatus == null || usuario.Estatus == EmpleadoModel.Activo)
                    && db.Set<EmpleadoModel>().Any(empleado =>
                        empleado.Id == usuario.IdEmpleado && empleado.Estatus == EmpleadoModel.Activo))))
            .SingleOrDefaultAsync(cancelacion);

    public Task Borrar(string hashToken, CancellationToken cancelacion) =>
        db.Set<SesionModel>().Where(sesion => sesion.TokenHash == hashToken).ExecuteDeleteAsync(cancelacion);
}
