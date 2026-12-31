using Certus.Api.Modules.Calendario.Domain;
using Certus.Api.Modules.Empleados.Domain;
using Certus.Api.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Certus.Api.Modules.Calendario.Infrastructure;

public sealed class FechasCalendario(CertusDbContext db)
    : Repositorio<FechaCalendario>(db), IFechasCalendario
{
    public async Task<IReadOnlyList<FechaCalendario>> Entre(
        DateOnly desde, DateOnly hasta, CancellationToken cancelacion) =>
        await Tabla.AsNoTracking()
            .Where(f => f.Fecha >= desde && f.Fecha <= hasta)
            .ToListAsync(cancelacion);

    public async Task<bool> Borrar(Guid id, Borrado borrado, CancellationToken cancelacion) =>
        await Tabla.Where(f => f.Id == id).Borrar(borrado, cancelacion) > 0;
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
        tabla.ConBorradoLogico(typeof(Empleado));
    }
}
