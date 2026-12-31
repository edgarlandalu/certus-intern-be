using Certus.Api.Modules.Calendario.Domain;
using Certus.Api.Modules.Empleados.Domain;
using Certus.Api.Modules.Horarios.Domain;
using Certus.Api.Modules.Organizacion.Infrastructure;
using Certus.Api.Modules.Roles.Application;
using Certus.Api.Modules.Roles.Domain;
using Certus.Api.Modules.Roles.Infrastructure;
using Certus.Api.Modules.Vacaciones.Application;
using Certus.Api.Modules.Vacaciones.Domain;
using Certus.Api.Shared;
using Microsoft.EntityFrameworkCore;
using UsuarioActual = Certus.Api.Modules.Vacaciones.Domain.UsuarioActual;

namespace Certus.Api.Modules.Vacaciones.Infrastructure;

public sealed class Usuarios(ResolverAlcance resolverAlcance) : IUsuarios
{
    public async Task<UsuarioActual> Buscar(Guid idUsuario, CancellationToken cancelacion)
    {
        var (rol, idEmpleado, departamentos) = await resolverAlcance.Ejecutar(idUsuario, cancelacion);
        return new UsuarioActual(
            idEmpleado,
            rol.Base.ARolBase(),
            departamentos,
            VeTodas: rol.Tiene(Permiso.VacacionesVerTodas),
            CancelaAprobadas: rol.Tiene(Permiso.VacacionesCancelarAprobadas),
            AdministraMotivos: rol.Tiene(Permiso.VacacionesAdministrarMotivos));
    }
}

public sealed class Descansos(IFechasCalendario fechas) : IDescansos
{
    public async Task<IReadOnlySet<DateOnly>> Entre(DateOnly desde, DateOnly hasta, CancellationToken cancelacion)
    {
        var deLey = Enumerable.Range(desde.Year, hasta.Year - desde.Year + 1)
            .SelectMany(FechasCalculadas.DescansosOficiales)
            .Select(descanso => descanso.Fecha);
        var registrados = (await fechas.Entre(desde, hasta, cancelacion))
            .Where(fecha => fecha.Tipo is TipoFecha.DESCANSO_OFICIAL)
            .Select(fecha => fecha.Fecha);
        return deLey.Concat(registrados).ToHashSet();
    }
}

public sealed class HorariosDePersonas(IAsignaciones asignaciones) : IHorariosDePersonas
{
    public async Task<IReadOnlyDictionary<DateOnly, bool>> Trabaja(
        Guid idEmpleado, DateOnly desde, DateOnly hasta, CancellationToken cancelacion) =>
        (await asignaciones.DePersonas([idEmpleado], cancelacion))[idEmpleado]
            .Entre(desde, hasta)
            .Where(dia => dia.Origen is not OrigenHorario.SIN_HORARIO)
            .ToDictionary(dia => dia.Fecha, dia => dia.Jornada is not null);
}

public sealed class Plantilla(CertusDbContext db) : IPlantilla
{
    public async Task<EmpleadoDeVacaciones?> Buscar(Guid idEmpleado, CancellationToken cancelacion) =>
        (await Leer(db.Set<Empleado>().Where(e => e.Id == idEmpleado), cancelacion)).GetValueOrDefault(idEmpleado);

    public Task<IReadOnlyDictionary<Guid, EmpleadoDeVacaciones>> Buscar(
        IReadOnlyCollection<Guid> idsEmpleado, CancellationToken cancelacion) =>
        Leer(db.Set<Empleado>().Where(e => idsEmpleado.Contains(e.Id)), cancelacion);

    public async Task<IReadOnlyDictionary<Guid, IReadOnlyList<Encargado>>> Encargados(
        IReadOnlyCollection<Guid> departamentos, CancellationToken cancelacion)
    {
        var superiores = (await db.Dependencias()
                .Where(j => departamentos.Contains(j.IdDepartamento))
                .Select(j => new { j.IdDepartamento, Superior = j.IdDepartamentoResponde!.Value })
                .ToListAsync(cancelacion))
            .ToLookup(fila => fila.IdDepartamento, fila => fila.Superior);

        var todos = departamentos.Concat(superiores.SelectMany(superior => superior)).Distinct().ToArray();
        var aCargo = (await (
                from jefe in db.JefesVigentes()
                join activo in RolesDeActivos() on jefe.IdEmpleado equals activo.IdEmpleado
                where todos.Contains(jefe.IdDepartamento)
                select new { jefe.IdDepartamento, jefe.IdEmpleado, activo.RolBase })
            .ToListAsync(cancelacion))
            .ToLookup(fila => fila.IdDepartamento, fila => new Encargado(fila.IdEmpleado, fila.RolBase.ARolBase()));

        return departamentos.ToDictionary(
            propio => propio,
            IReadOnlyList<Encargado> (propio) =>
            [
                .. aCargo[propio],
                .. superiores[propio].SelectMany(superior => aCargo[superior]).Where(e => e.Rol is RolBase.GERENTE),
            ]);
    }

    public Task<bool> HayGerenciaGeneral(CancellationToken cancelacion) =>
        RolesDeActivos().AnyAsync(activo => activo.RolBase == NombreRol.GERENCIA_GENERAL, cancelacion);

    private async Task<IReadOnlyDictionary<Guid, EmpleadoDeVacaciones>> Leer(
        IQueryable<Empleado> empleados, CancellationToken cancelacion) =>
        (await empleados
            .Select(e => new { e.Id, e.Nombre, e.Paterno, e.Materno, e.Alta, e.IdDepartamento })
            .ToListAsync(cancelacion))
        .ToDictionary(e => e.Id, e => new EmpleadoDeVacaciones(
            e.Id,
            Empleado.NombreCompleto(e.Nombre, e.Paterno, e.Materno),
            e.Alta is { } alta ? DateOnly.FromDateTime(alta.DateTime) : null,
            e.IdDepartamento));

    private IQueryable<RolDeActivo> RolesDeActivos() =>
        from empleado in db.Set<Empleado>()
        join asignado in db.Set<RolEmpleadoModel>() on empleado.Id equals asignado.IdEmpleado
        join rol in db.Set<RolCatalogoModel>() on asignado.IdRol equals rol.Id
        where empleado.Estatus == Empleado.Activo
        select new RolDeActivo { IdEmpleado = empleado.Id, RolBase = rol.RolBase };

    private sealed class RolDeActivo
    {
        public Guid IdEmpleado { get; init; }
        public NombreRol RolBase { get; init; }
    }
}

public static class RolesDeVacaciones
{
    public static RolBase ARolBase(this NombreRol rol) => Enum.Parse<RolBase>(rol.ToString());
}
