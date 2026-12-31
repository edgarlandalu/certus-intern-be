using Certus.Api.Modules.Empleados.Domain;
using Certus.Api.Modules.Horarios.Application;
using Certus.Api.Modules.Horarios.Domain;
using Certus.Api.Modules.Roles.Application;
using Certus.Api.Modules.Roles.Domain;
using Certus.Api.Modules.Vacaciones.Application;
using Certus.Api.Modules.Vacaciones.Domain;
using Certus.Api.Shared;
using Microsoft.EntityFrameworkCore;
using UsuarioActual = Certus.Api.Modules.Horarios.Domain.UsuarioActual;

namespace Certus.Api.Modules.Horarios.Infrastructure;

public sealed class Personal(ResolverAlcance resolverAlcance, IEmpleados empleados, CertusDbContext db) : IPersonal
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
        .ToDictionary(
            e => e.Id, e => Persona(e.Id, e.Nombre, e.Paterno, e.Materno, e.Alta, e.IdDepartamento, e.Estatus));

    /// <summary>Con el listado de empleados: la regla de a quién se ve queda en un solo lugar.</summary>
    public async Task<Listado<Persona>> ListarActivas(
        UsuarioActual usuario, Guid? idDepartamento, Pagina pagina, CancellationToken cancelacion)
    {
        var (activos, total) = await empleados.Listar(
            new AlcanceEmpleados(usuario.EsRh, usuario.IdEmpleado, usuario.DepartamentosACargo),
            new FiltroEmpleados(Estatus: Empleado.Activo, IdDepartamento: idDepartamento),
            pagina,
            cancelacion);
        return new(
            [
                .. activos.Select(
                    e => Persona(e.Id, e.Nombre, e.Paterno, e.Materno, e.Alta, e.IdDepartamento, e.Estatus)),
            ],
            total);
    }

    private static Persona Persona(
        Guid id,
        string? nombre,
        string? paterno,
        string? materno,
        DateTimeOffset? alta,
        Guid? idDepartamento,
        string? estatus) =>
        new(
            id,
            Empleado.NombreCompleto(nombre, paterno, materno) is { Length: > 0 } completo ? completo : id.ToString(),
            alta is { } fecha ? DateOnly.FromDateTime(fecha.DateTime) : null,
            idDepartamento,
            Activa: estatus == Empleado.Activo);
}

/// <summary>Usa los mismos descansos con los que se cuentan las vacaciones.</summary>
public sealed class DescansosOficiales(IDescansos descansos) : IDescansosOficiales
{
    public Task<IReadOnlySet<DateOnly>> Entre(DateOnly desde, DateOnly hasta, CancellationToken cancelacion) =>
        descansos.Entre(desde, hasta, cancelacion);
}

public sealed class Ausencias(CertusDbContext db) : IAusencias
{
    public async Task<IReadOnlyList<Ausencia>> Aprobadas(
        IReadOnlyCollection<Guid> idsEmpleado, DateOnly desde, DateOnly hasta, CancellationToken cancelacion) =>
        await db.Set<Solicitud>()
            .Where(s => idsEmpleado.Contains(s.IdEmpleado)
                && s.Estatus == EstatusSolicitud.APROBADA
                && s.FechaInicio <= hasta
                && s.FechaFin >= desde)
            .Select(s => new Ausencia(
                s.IdEmpleado,
                s.FechaInicio,
                s.FechaFin,
                s.IdMotivo == null ? TipoAusencia.VACACIONES : TipoAusencia.PERMISO))
            .ToListAsync(cancelacion);
}
