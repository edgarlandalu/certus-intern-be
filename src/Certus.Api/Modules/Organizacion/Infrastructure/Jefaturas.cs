using Certus.Api.Modules.Empleados.Domain;
using Certus.Api.Modules.Organizacion.Domain;
using Certus.Api.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Certus.Api.Modules.Organizacion.Infrastructure;

public sealed class Jefaturas(CertusDbContext db) : Repositorio<Jefatura>(db), IJefaturas
{
    public async Task<bool> DarDeBaja(Guid id, CancellationToken cancelacion) =>
        await Tabla.Where(j => j.Id == id)
            .ExecuteUpdateAsync(fila => fila.SetProperty(j => j.Estatus, Jefatura.Baja), cancelacion) > 0;

    // Dos índices únicos de la tabla impiden repetir una jefatura vigente en el departamento: uq_jefes_vigentes_empleado
    // por persona y uq_jefes_vigentes_puesto por puesto, cuando no hay persona.
    protected override Exception Duplicado() => new JefaturaRepetidaException();
}

public sealed class JefaturaConfiguration : IEntityTypeConfiguration<Jefatura>
{
    public void Configure(EntityTypeBuilder<Jefatura> tabla)
    {
        tabla.ToTable("detalle_departamentos_jefes");
        tabla.Property(j => j.Id).HasColumnName("id").ValueGeneratedNever();
        tabla.Property(j => j.IdDepartamento).HasColumnName("id_departamento");
        tabla.Property(j => j.IdPuesto).HasColumnName("id_puesto");
        tabla.Property(j => j.IdDepartamentoResponde).HasColumnName("id_departamento_responde");
        tabla.Property(j => j.IdEmpleado).HasColumnName("id_empleado");
        tabla.Property(j => j.FechaAlta).HasColumnName("fecha_alta");
        tabla.Property(j => j.Estatus).HasColumnName("estatus").HasMaxLength(5).IsUnicode(false);
        tabla.Referencia(typeof(Departamento), nameof(Jefatura.IdDepartamento));
        tabla.Referencia(typeof(Departamento), nameof(Jefatura.IdDepartamentoResponde));
        tabla.Referencia(typeof(Puesto), nameof(Jefatura.IdPuesto));
        tabla.Referencia(typeof(Empleado), nameof(Jefatura.IdEmpleado));
        tabla.HasIndex(j => j.IdDepartamento).HasDatabaseName("ix_detalle_departamentos_jefes_id_departamento");
        tabla.HasIndex(j => j.IdDepartamentoResponde).HasDatabaseName("ix_detalle_departamentos_jefes_id_departamento_responde");
        tabla.HasIndex(j => j.IdEmpleado).HasDatabaseName("ix_detalle_departamentos_jefes_id_empleado");
        tabla.HasIndex(j => j.IdPuesto).HasDatabaseName("ix_detalle_departamentos_jefes_id_puesto");
        tabla.HasIndex(j => new { j.IdDepartamento, j.IdEmpleado })
            .IsUnique()
            .HasFilter("[estatus]='A' AND [id_empleado] IS NOT NULL")
            .HasDatabaseName("uq_jefes_vigentes_empleado");
        tabla.HasIndex(j => new { j.IdDepartamento, j.IdPuesto })
            .IsUnique()
            .HasFilter("[estatus]='A' AND [id_empleado] IS NULL")
            .HasDatabaseName("uq_jefes_vigentes_puesto");
    }
}
