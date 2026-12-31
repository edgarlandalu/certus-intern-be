using Certus.Api.Modules.Horarios.Domain;
using Certus.Api.Shared;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Certus.Api.Modules.Horarios.Infrastructure;

public sealed class RepositorioHorarios(CertusDbContext db) : IHorarios
{
    private DbSet<HorarioModel> Tabla => db.Set<HorarioModel>();

    private DbSet<HorarioDiaModel> TablaDias => db.Set<HorarioDiaModel>();

    public Task<IReadOnlyList<Horario>> Listar(CancellationToken cancelacion) =>
        Leer(Tabla, TablaDias, cancelacion);

    public async Task<Horario?> Buscar(Guid id, CancellationToken cancelacion) =>
        (await Leer(Tabla.Where(h => h.Id == id), TablaDias.Where(d => d.IdHorario == id), cancelacion)).SingleOrDefault();

    public Task Bloquear(Guid id, CancellationToken cancelacion) =>
        db.Bloquear<HorarioModel>(h => h.Id == id, fila => fila.SetProperty(h => h.Activo, h => h.Activo), cancelacion);

    public async Task Crear(Horario horario, CancellationToken cancelacion)
    {
        db.Add(new HorarioModel { Id = horario.Id, Nombre = horario.Nombre, Activo = horario.Activo });
        db.AddRange(horario.Versiones.SelectMany(version => Filas(horario.Id, version)));
        try
        {
            await db.SaveChangesAsync(cancelacion);
        }
        catch (DbUpdateException error) when (error.InnerException is SqlException causa && causa.EsDuplicado())
        {
            throw new HorarioRepetidoException(horario.Nombre);
        }
    }

    public async Task Editar(Guid id, string? nombre, bool? activo, CancellationToken cancelacion)
    {
        try
        {
            await Tabla.Where(h => h.Id == id).ExecuteUpdateAsync(
                fila => fila
                    .SetProperty(h => h.Nombre, h => nombre ?? h.Nombre)
                    .SetProperty(h => h.Activo, h => activo ?? h.Activo),
                cancelacion);
        }
        catch (SqlException error) when (error.EsDuplicado())
        {
            throw new HorarioRepetidoException(nombre!);
        }
    }

    public async Task GuardarDias(Guid id, DiasDeHorario dias, Borrado reemplazo, CancellationToken cancelacion)
    {
        await TablaDias.Where(d => d.IdHorario == id && d.Desde == dias.Desde).Borrar(reemplazo, cancelacion);
        db.AddRange(Filas(id, dias));
        await db.SaveChangesAsync(cancelacion);
    }

    private static async Task<IReadOnlyList<Horario>> Leer(
        IQueryable<HorarioModel> horarios, IQueryable<HorarioDiaModel> dias, CancellationToken cancelacion)
    {
        var filas = await horarios.AsNoTracking().OrderBy(h => h.Nombre).ToListAsync(cancelacion);
        var versiones = await dias.PorHorario(cancelacion);
        return [.. filas.Select(fila => new Horario(fila.Id, fila.Nombre, fila.Activo, [.. versiones[fila.Id]]))];
    }

    private static IEnumerable<HorarioDiaModel> Filas(Guid idHorario, DiasDeHorario version) =>
        version.Dias.Select(dia => new HorarioDiaModel
        {
            Id = Guid.NewGuid(),
            IdHorario = idHorario,
            Desde = version.Desde,
            DiaSemana = dia.Key.Numero(),
            Entrada = dia.Value.Entrada,
            Salida = dia.Value.Salida,
            MinutosDescanso = dia.Value.MinutosDescanso,
            DescansoCuenta = dia.Value.DescansoCuenta,
        });
}

public static class VersionesGuardadas
{
    /// <summary>Las versiones de cada horario, en orden de fecha.</summary>
    public static async Task<ILookup<Guid, DiasDeHorario>> PorHorario(
        this IQueryable<HorarioDiaModel> dias, CancellationToken cancelacion) =>
        (await dias.AsNoTracking().ToListAsync(cancelacion))
            .GroupBy(dia => (dia.IdHorario, dia.Desde))
            .OrderBy(version => version.Key.Desde)
            .ToLookup(version => version.Key.IdHorario, version => new DiasDeHorario(
                version.Key.Desde,
                version.ToDictionary(
                    dia => DiaDeLaSemana.De(dia.DiaSemana),
                    dia => new Jornada(dia.Entrada, dia.Salida, dia.MinutosDescanso, dia.DescansoCuenta))));
}
