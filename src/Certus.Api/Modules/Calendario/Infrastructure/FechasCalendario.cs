using Certus.Api.Modules.Calendario.Domain;
using Certus.Api.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Certus.Api.Modules.Calendario.Infrastructure;

public sealed class FechasCalendario(CertusDbContext db) : IFechasCalendario
{
    public async Task<IReadOnlyList<FechaCalendario>> Entre(
        DateOnly desde, DateOnly hasta, CancellationToken cancelacion) =>
        await db.Set<FechaCalendario>()
            .AsNoTracking()
            .Where(f => f.Fecha >= desde && f.Fecha <= hasta)
            .ToListAsync(cancelacion);

    public Task<FechaCalendario?> Buscar(Guid id, CancellationToken cancelacion) =>
        db.Set<FechaCalendario>().SingleOrDefaultAsync(f => f.Id == id, cancelacion);

    public Task Crear(FechaCalendario fecha, CancellationToken cancelacion)
    {
        db.Add(fecha);
        return db.SaveChangesAsync(cancelacion);
    }

    public async Task<bool> Actualizar(FechaCalendario fecha, CancellationToken cancelacion)
    {
        if (await db.Set<FechaCalendario>().FindAsync([fecha.Id], cancelacion) is not { } guardada)
        {
            return false;
        }

        // Escribe solo las columnas que cambiaron: dos ediciones simultáneas de campos distintos no se pisan.
        db.Entry(guardada).CurrentValues.SetValues(fecha);
        try
        {
            await db.SaveChangesAsync(cancelacion);
            return true;
        }
        catch (DbUpdateConcurrencyException) // La borraron después de leerla.
        {
            return false;
        }
    }

    public async Task<bool> Borrar(Guid id, CancellationToken cancelacion) =>
        await db.Set<FechaCalendario>().Where(f => f.Id == id).ExecuteDeleteAsync(cancelacion) > 0;
}

public sealed class FechaCalendarioConfiguration : IEntityTypeConfiguration<FechaCalendario>
{
    public void Configure(EntityTypeBuilder<FechaCalendario> tabla)
    {
        tabla.ToTable("fechas_calendario");
        tabla.Property(f => f.Id).HasColumnName("id").ValueGeneratedNever();
        tabla.Property(f => f.Titulo).HasColumnName("titulo").HasMaxLength(100).IsUnicode(false);
        tabla.Property(f => f.Fecha).HasColumnName("fecha");
        tabla.Property(f => f.Tipo).HasColumnName("tipo").HasConversion<string>().HasMaxLength(20).IsUnicode(false);
        tabla.Property(f => f.Descripcion).HasColumnName("descripcion").IsUnicode(false);
        tabla.HasIndex(f => f.Fecha).HasDatabaseName("ix_fechas_calendario_fecha");
    }
}
