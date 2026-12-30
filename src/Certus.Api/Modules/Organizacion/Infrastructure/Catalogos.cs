using Certus.Api.Modules.Organizacion.Domain;
using Certus.Api.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Certus.Api.Modules.Organizacion.Infrastructure;

public sealed class Departamentos(CertusDbContext db) : Repositorio<Departamento>(db)
{
    protected override Exception Duplicado() => new NombreRegistradoException("departamento");

    protected override Exception EnUso(Guid id) => new CatalogoEnUsoException("El departamento");
}

public sealed class Puestos(CertusDbContext db) : Repositorio<Puesto>(db)
{
    protected override Exception Duplicado() => new NombreRegistradoException("puesto");

    protected override Exception EnUso(Guid id) => new CatalogoEnUsoException("El puesto");
}

/// <summary>Las oficinas admiten nombres repetidos.</summary>
public sealed class Oficinas(CertusDbContext db) : Repositorio<Oficina>(db)
{
    protected override Exception EnUso(Guid id) => new CatalogoEnUsoException("La oficina");
}

public sealed class CatalogosConfiguration
    : IEntityTypeConfiguration<Departamento>, IEntityTypeConfiguration<Puesto>, IEntityTypeConfiguration<Oficina>
{
    private const int LargoNombre = 100;
    private const int LargoDescripcion = 255;

    public void Configure(EntityTypeBuilder<Departamento> tabla)
    {
        tabla.ToTable("departamentos");
        tabla.Property(d => d.Id).HasColumnName("id").ValueGeneratedNever();
        tabla.Property(d => d.Nombre).HasColumnName("nombre").HasMaxLength(LargoNombre).IsUnicode(false);
        tabla.Property(d => d.Descripcion).HasColumnName("descripcion").HasMaxLength(LargoDescripcion).IsUnicode(false);
        tabla.HasIndex(d => d.Nombre).IsUnique().HasDatabaseName("uq_departamentos_nombre");
    }

    public void Configure(EntityTypeBuilder<Puesto> tabla)
    {
        tabla.ToTable("puestos");
        tabla.Property(p => p.Id).HasColumnName("id").ValueGeneratedNever();
        tabla.Property(p => p.Nombre).HasColumnName("nombre").HasMaxLength(LargoNombre).IsUnicode(false);
        tabla.Property(p => p.Nivel).HasColumnName("nivel");
        tabla.Property(p => p.Descripcion).HasColumnName("descripcion").HasMaxLength(LargoDescripcion).IsUnicode(false);
        tabla.HasIndex(p => p.Nombre).IsUnique().HasDatabaseName("uq_puestos_nombre");
    }

    public void Configure(EntityTypeBuilder<Oficina> tabla)
    {
        tabla.ToTable("oficinas");
        tabla.Property(o => o.Id).HasColumnName("id").ValueGeneratedNever();
        tabla.Property(o => o.Nombre).HasColumnName("nombre").HasMaxLength(LargoNombre).IsUnicode(false);
        tabla.Property(o => o.Fecha).HasColumnName("fecha");
    }
}
