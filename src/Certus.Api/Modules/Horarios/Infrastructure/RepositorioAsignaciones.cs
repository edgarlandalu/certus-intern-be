using Certus.Api.Modules.Empleados.Domain;
using Certus.Api.Modules.Horarios.Domain;
using Certus.Api.Shared;
using Microsoft.EntityFrameworkCore;

namespace Certus.Api.Modules.Horarios.Infrastructure;

public sealed class RepositorioAsignaciones(CertusDbContext db) : IAsignaciones
{
    private DbSet<AsignacionHorarioModel> Tabla => db.Set<AsignacionHorarioModel>();

    private DbSet<CambioHorarioModel> TablaCambios => db.Set<CambioHorarioModel>();

    public async Task BloquearPersonas(IEnumerable<Guid> idsEmpleado, CancellationToken cancelacion)
    {
        // Una por una y en orden: dos operaciones con las mismas personas no se esperan entre sí.
        foreach (var id in idsEmpleado.Distinct().Order())
        {
            await db.Bloquear<Empleado>(
                e => e.Id == id, fila => fila.SetProperty(e => e.Estatus, e => e.Estatus), cancelacion);
        }
    }

    public async Task<IReadOnlyDictionary<Guid, HorarioVigente>> DePersonas(
        IReadOnlyCollection<Guid> idsEmpleado, CancellationToken cancelacion)
    {
        var filas = await Tabla.AsNoTracking()
            .Where(a => idsEmpleado.Contains(a.IdEmpleado))
            .OrderBy(a => a.Desde)
            .ToListAsync(cancelacion);
        var cambios = (await TablaCambios.AsNoTracking()
                .Where(c => idsEmpleado.Contains(c.IdEmpleado))
                .ToListAsync(cancelacion))
            .ToLookup(c => c.IdEmpleado, c => new CambioDeDia(c.Fecha, Jornada(c)));

        // No lee la tabla horarios: quien cambia un horario la tiene bloqueada mientras espera a estas personas.
        var idsHorario = filas.Select(a => a.IdHorario).Distinct().ToArray();
        var versiones = await db.Set<HorarioDiaModel>()
            .Where(d => idsHorario.Contains(d.IdHorario))
            .PorHorario(cancelacion);
        var asignadas = filas.ToLookup(
            a => a.IdEmpleado, a => new Asignacion(a.Id, a.IdHorario, [.. versiones[a.IdHorario]], a.Desde, a.Hasta));
        return idsEmpleado.ToDictionary(id => id, id => new HorarioVigente([.. asignadas[id]], [.. cambios[id]]));
    }

    public async Task<IReadOnlyList<Guid>> PersonasCon(
        IReadOnlyCollection<Guid> idsHorario, CancellationToken cancelacion) =>
        await Tabla.Where(a => idsHorario.Contains(a.IdHorario))
            .Select(a => a.IdEmpleado).Distinct().ToListAsync(cancelacion);

    public async Task<IReadOnlyList<AsignacionGuardada>> Listar(Guid idEmpleado, CancellationToken cancelacion) =>
        await Tabla.Where(a => a.IdEmpleado == idEmpleado)
            .OrderByDescending(a => a.Desde).ThenBy(a => a.Id)
            .Select(a => new AsignacionGuardada(a.Id, a.IdHorario, a.Desde, a.Hasta, a.Motivo, a.Acuerdo))
            .ToListAsync(cancelacion);

    public async Task<(Guid IdEmpleado, Guid IdHorario)?> Buscar(Guid id, CancellationToken cancelacion) =>
        await Tabla.AsNoTracking().SingleOrDefaultAsync(a => a.Id == id, cancelacion) is { } fila
            ? (fila.IdEmpleado, fila.IdHorario)
            : null;

    public Task Agregar(
        IReadOnlyDictionary<Guid, Asignacion> porEmpleado, Rastro rastro, CancellationToken cancelacion)
    {
        db.AddRange(porEmpleado.Select(par => new AsignacionHorarioModel
        {
            Id = par.Value.Id,
            IdEmpleado = par.Key,
            IdHorario = par.Value.IdHorario,
            Desde = par.Value.Desde,
            Hasta = par.Value.Hasta,
            Motivo = rastro.Motivo,
            Acuerdo = rastro.Acuerdo,
            IdAutor = rastro.IdAutor,
            CreadaEn = rastro.Fecha,
        }));
        return db.SaveChangesAsync(cancelacion);
    }

    public Task MoverFinal(Guid id, DateOnly hasta, CancellationToken cancelacion) =>
        Tabla.Where(a => a.Id == id).ExecuteUpdateAsync(fila => fila.SetProperty(a => a.Hasta, hasta), cancelacion);

    public Task Borrar(Guid id, Borrado borrado, CancellationToken cancelacion) =>
        Tabla.Where(a => a.Id == id).Borrar(borrado, cancelacion);

    public async Task GuardarCambio(
        Guid idEmpleado, CambioDeDia cambio, Rastro rastro, CancellationToken cancelacion)
    {
        var reemplazo = new Borrado(rastro.IdAutor, rastro.Fecha, rastro.Motivo);
        await BorrarCambio(idEmpleado, cambio.Fecha, reemplazo, cancelacion);
        db.Add(new CambioHorarioModel
        {
            Id = Guid.NewGuid(),
            IdEmpleado = idEmpleado,
            Fecha = cambio.Fecha,
            Entrada = cambio.Jornada?.Entrada,
            Salida = cambio.Jornada?.Salida,
            MinutosDescanso = cambio.Jornada?.MinutosDescanso,
            DescansoCuenta = cambio.Jornada?.DescansoCuenta,
            Motivo = rastro.Motivo,
            IdAutor = rastro.IdAutor,
            CreadoEn = rastro.Fecha,
        });
        await db.SaveChangesAsync(cancelacion);
    }

    public Task BorrarCambio(
        Guid idEmpleado, DateOnly fecha, Borrado borrado, CancellationToken cancelacion) =>
        TablaCambios.Where(c => c.IdEmpleado == idEmpleado && c.Fecha == fecha).Borrar(borrado, cancelacion);

    private static Jornada? Jornada(CambioHorarioModel cambio) =>
        cambio is { Entrada: { } entrada, Salida: { } salida, MinutosDescanso: { } minutos, DescansoCuenta: { } cuenta }
            ? new Jornada(entrada, salida, minutos, cuenta)
            : null;
}
