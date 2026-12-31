using Certus.Api.Modules.Empleados.Domain;
using Certus.Api.Modules.Horarios.Application;
using Certus.Api.Modules.Horarios.Domain;
using Certus.Api.Modules.Roles.Application;
using Certus.Api.Modules.Roles.Domain;
using Certus.Api.Modules.Vacaciones.Application;
using Certus.Api.Shared;
using Microsoft.EntityFrameworkCore;

namespace Certus.Api.Modules.Horarios.Infrastructure;

public sealed class Personal(ResolverAlcance resolverAlcance, CertusDbContext db) : IPersonal
{
    public async Task<UsuarioActual> Usuario(Guid idUsuario, CancellationToken cancelacion)
    {
        var (rol, idEmpleado, departamentos) = await resolverAlcance.Ejecutar(idUsuario, cancelacion);
        return new UsuarioActual(idEmpleado, EsRh: rol.Base is NombreRol.RH, departamentos);
    }

    public async Task<IReadOnlyDictionary<Guid, Persona>> Buscar(
        IReadOnlyCollection<Guid> idsEmpleado, CancellationToken cancelacion) =>
        (await db.Set<Empleado>()
            .Where(e => idsEmpleado.Contains(e.Id))
            .Select(e => new { e.Id, e.Nombre, e.Paterno, e.Materno, e.Alta, e.IdDepartamento, e.Estatus })
            .ToListAsync(cancelacion))
        .ToDictionary(e => e.Id, e => new Persona(
            e.Id,
            Empleado.NombreCompleto(e.Nombre, e.Paterno, e.Materno) is { Length: > 0 } nombre ? nombre : e.Id.ToString(),
            e.Alta is { } alta ? DateOnly.FromDateTime(alta.DateTime) : null,
            e.IdDepartamento,
            Activa: e.Estatus == Empleado.Activo));
}

/// <summary>Usa los mismos descansos con los que se cuentan las vacaciones.</summary>
public sealed class DescansosOficiales(IDescansos descansos) : IDescansosOficiales
{
    public Task<IReadOnlySet<DateOnly>> Entre(DateOnly desde, DateOnly hasta, CancellationToken cancelacion) =>
        descansos.Entre(desde, hasta, cancelacion);
}
