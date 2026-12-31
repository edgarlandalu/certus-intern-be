using Certus.Api.Modules.Empleados.Domain;
using Certus.Api.Modules.Organizacion.Domain;
using Certus.Api.Shared;

namespace Certus.Api.Modules.Organizacion.Infrastructure;

public sealed class JefeVigente
{
    public Guid IdDepartamento { get; init; }
    public Guid IdEmpleado { get; init; }
}

/// <summary>Quién está a cargo de cada departamento, para los módulos que deciden permisos con ello.</summary>
public static class JefaturasVigentes
{
    /// <summary>El jefe es la persona nombrada o, si no hay, quien ocupe el puesto.</summary>
    public static IQueryable<JefeVigente> JefesVigentes(this CertusDbContext db) =>
        from jefatura in db.Set<Jefatura>()
        where jefatura.Estatus == Jefatura.Vigente
        from empleado in db.Set<Empleado>()
        where jefatura.IdEmpleado == empleado.Id
            || (jefatura.IdEmpleado == null && jefatura.IdPuesto == empleado.IdPuesto)
        select new JefeVigente { IdDepartamento = jefatura.IdDepartamento, IdEmpleado = empleado.Id };

    /// <summary>
    /// Filas que dicen a cuál responde cada departamento. Uno sin jefe vigente conserva el superior de su última fila.
    /// </summary>
    public static IQueryable<Jefatura> Dependencias(this CertusDbContext db)
    {
        var jefaturas = db.Set<Jefatura>();
        return jefaturas
            .Where(j => j.IdDepartamentoResponde != null)
            .Where(j => j.Estatus == Jefatura.Vigente
                || (!jefaturas.Any(otra => otra.IdDepartamento == j.IdDepartamento && otra.Estatus == Jefatura.Vigente)
                    && j.FechaAlta == jefaturas
                        .Where(otra => otra.IdDepartamento == j.IdDepartamento)
                        .Max(otra => otra.FechaAlta)));
    }
}
