using Certus.Api.Modules.Organizacion.Infrastructure;
using Certus.Api.Modules.Roles.Application;
using Certus.Api.Shared;
using Microsoft.EntityFrameworkCore;

namespace Certus.Api.Modules.Roles.Infrastructure;

public sealed class Organigrama(CertusDbContext db) : IOrganigrama
{
    public async Task<IReadOnlyCollection<Guid>> DepartamentosACargo(Guid idEmpleado, CancellationToken cancelacion) =>
        await db.JefesVigentes()
            .Where(jefe => jefe.IdEmpleado == idEmpleado)
            .Select(jefe => jefe.IdDepartamento)
            .ToListAsync(cancelacion);

    public async Task<IReadOnlyCollection<Guid>> DepartamentosQueRespondenA(
        IReadOnlyCollection<Guid> departamentos, CancellationToken cancelacion) =>
        await db.Dependencias()
            .Where(j => departamentos.Contains(j.IdDepartamentoResponde!.Value))
            .Select(j => j.IdDepartamento)
            .ToListAsync(cancelacion);
}
