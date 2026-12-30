using Certus.Api.Modules.Auth.Application;
using Certus.Api.Modules.Empleados.Domain;
using Certus.Api.Shared;
using Microsoft.EntityFrameworkCore;

namespace Certus.Api.Modules.Auth.Infrastructure;

public sealed class EmpleadosParaAcceso(CertusDbContext db) : IEmpleadosParaAcceso
{
    public Task<EmpleadoParaAcceso?> Buscar(Guid idEmpleado, CancellationToken cancelacion) =>
        db.Set<Empleado>().Where(empleado => empleado.Id == idEmpleado)
            .Select(empleado => new EmpleadoParaAcceso(
                empleado.Id, empleado.CorreoEmpresarial, empleado.Estatus == Empleado.Activo))
            .SingleOrDefaultAsync(cancelacion);
}
