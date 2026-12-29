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
    }
}
