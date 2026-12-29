using Certus.Api.Modules.Empleados.Infrastructure;
using Certus.Api.Modules.Organizacion.Application;
using Certus.Api.Shared;
using Microsoft.EntityFrameworkCore;

namespace Certus.Api.Modules.Organizacion.Infrastructure;

public sealed class DirectorioEmpleados(CertusDbContext db) : IDirectorioEmpleados
{
    public Task<bool> Existe(Guid idEmpleado, CancellationToken cancelacion) =>
        db.Set<EmpleadoModel>().AnyAsync(e => e.Id == idEmpleado, cancelacion);
}
