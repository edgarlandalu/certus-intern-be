using Certus.Api.Modules.Empleados.Domain;
using Certus.Api.Modules.Vacaciones.Domain;
using Certus.Api.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Certus.Api.Modules.Vacaciones.Infrastructure;

public sealed class Movimientos(CertusDbContext db) : IMovimientos
{
    public async Task<IReadOnlyList<Movimiento>> DeEmpleado(Guid idEmpleado, CancellationToken cancelacion) =>
        await db.Set<Movimiento>().AsNoTracking().Where(m => m.IdEmpleado == idEmpleado).ToListAsync(cancelacion);

    public Task Agregar(IEnumerable<Movimiento> movimientos, CancellationToken cancelacion)
    {
        db.AddRange(movimientos);
        return db.SaveChangesAsync(cancelacion);
    }
}

public sealed class MovimientoConfiguration : IEntityTypeConfiguration<Movimiento>
{
    public void Configure(EntityTypeBuilder<Movimiento> tabla)
    {
        tabla.ToTable("movimientos_vacaciones");
        tabla.Property(m => m.Id).HasColumnName("id").ValueGeneratedNever();
        tabla.Property(m => m.IdEmpleado).HasColumnName("id_empleado");
        tabla.Property(m => m.IdSolicitud).HasColumnName("id_solicitud");
        tabla.Property(m => m.AnioServicio).HasColumnName("anio_servicio");
        tabla.Property(m => m.Dias).HasColumnName("dias");
        tabla.Property(m => m.Tipo).HasColumnName("tipo").HasConversion<string>().HasMaxLength(20).IsUnicode(false);
        tabla.Property(m => m.Motivo).HasColumnName("motivo").HasMaxLength(255).IsUnicode(false);
        tabla.Property(m => m.Fecha).HasColumnName("fecha");
        tabla.Referencia(typeof(Empleado), nameof(Movimiento.IdEmpleado));
        tabla.Referencia(typeof(Solicitud), nameof(Movimiento.IdSolicitud));
        tabla.HasIndex(m => m.IdEmpleado).HasDatabaseName("ix_movimientos_vacaciones_id_empleado");
        tabla.HasIndex(m => m.IdSolicitud).HasDatabaseName("ix_movimientos_vacaciones_id_solicitud");
    }
}
