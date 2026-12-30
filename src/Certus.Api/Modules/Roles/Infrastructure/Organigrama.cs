using Certus.Api.Modules.Empleados.Domain;
using Certus.Api.Modules.Organizacion.Domain;
using Certus.Api.Modules.Roles.Application;
using Certus.Api.Shared;
using Microsoft.EntityFrameworkCore;

namespace Certus.Api.Modules.Roles.Infrastructure;

public sealed class Organigrama(CertusDbContext db) : IOrganigrama
{
    /// <summary>El jefe es la persona nombrada o, si no hay, quien ocupe el puesto.</summary>
    public async Task<IReadOnlyCollection<Guid>> DepartamentosACargo(Guid idEmpleado, CancellationToken cancelacion) =>
        await db.Set<Jefatura>()
            .Where(j => j.Estatus == Jefatura.Vigente
                && (j.IdEmpleado == idEmpleado
                    || (j.IdEmpleado == null
                        && db.Set<Empleado>().Any(e => e.Id == idEmpleado && e.IdPuesto == j.IdPuesto))))
            .Select(j => j.IdDepartamento)
            .ToListAsync(cancelacion);

    /// <summary>Un departamento sin jefe vigente conserva el superior de su última fila.</summary>
    public async Task<IReadOnlyCollection<Guid>> DepartamentosQueRespondenA(
        IReadOnlyCollection<Guid> departamentos, CancellationToken cancelacion)
    {
        var jefaturas = db.Set<Jefatura>();
        return await jefaturas
            .Where(j => j.IdDepartamentoResponde != null && departamentos.Contains(j.IdDepartamentoResponde.Value))
            .Where(j => j.Estatus == Jefatura.Vigente
                || (!jefaturas.Any(otra => otra.IdDepartamento == j.IdDepartamento && otra.Estatus == Jefatura.Vigente)
                    && j.FechaAlta == jefaturas
                        .Where(otra => otra.IdDepartamento == j.IdDepartamento)
                        .Max(otra => otra.FechaAlta)))
            .Select(j => j.IdDepartamento)
            .ToListAsync(cancelacion);
    }
}
