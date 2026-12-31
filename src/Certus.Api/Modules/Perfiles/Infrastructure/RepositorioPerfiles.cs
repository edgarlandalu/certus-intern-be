using Certus.Api.Modules.Organizacion.Domain;
using Certus.Api.Modules.Perfiles.Domain;
using Certus.Api.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Certus.Api.Modules.Perfiles.Infrastructure;

public sealed class RepositorioPerfiles(CertusDbContext db) : Repositorio<Perfil>(db)
{
    protected override Exception Duplicado() => new PerfilRepetidoException();

    protected override Exception ReferenciaInexistente() => new PerfilReferenciaInexistenteException();

    protected override Exception EnUso(Guid id) => new PerfilEnUsoException();
}

public sealed class PerfilConfiguration : IEntityTypeConfiguration<Perfil>
{
    public void Configure(EntityTypeBuilder<Perfil> tabla)
    {
        tabla.ToTable("perfiles");
        tabla.Property(p => p.Id).HasColumnName("id").ValueGeneratedNever();
        tabla.Property(p => p.Nombre).HasColumnName("nombre").HasMaxLength(100).IsUnicode(false);
        tabla.Property(p => p.IdDepartamento).HasColumnName("id_departamento");
        tabla.Property(p => p.IdPuesto).HasColumnName("id_puesto");
        tabla.Property(p => p.IdOficina).HasColumnName("id_oficina");
        tabla.Property(p => p.Estatus).HasColumnName("estatus").HasMaxLength(1).IsUnicode(false);
        tabla.Property(p => p.Fecha).HasColumnName("fecha");
        tabla.Property(p => p.Actualizacion).HasColumnName("actualizacion");
        tabla.Referencia(typeof(Departamento), nameof(Perfil.IdDepartamento));
        tabla.Referencia(typeof(Puesto), nameof(Perfil.IdPuesto));
        tabla.Referencia(typeof(Oficina), nameof(Perfil.IdOficina));
        tabla.HasIndex(p => p.Nombre).IsUnique().HasDatabaseName("uq_perfiles_nombre");
    }
}
