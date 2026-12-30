using Certus.Api.Modules.Roles.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Certus.Api.Modules.Roles.Infrastructure;

public sealed class RolCatalogoModel
{
    public Guid Id { get; init; }
    public required string Nombre { get; init; }
    public NombreRol RolBase { get; init; }
    public bool Activo { get; init; }
}

public sealed class RolEmpleadoModel
{
    public Guid Id { get; init; }
    public Guid IdEmpleado { get; init; }
    public Guid IdRol { get; init; }
}

/// <summary>Cada cambio de un rol agrega una fila completa; la más reciente es la vigente.</summary>
public sealed class PermisosRolModel
{
    public Guid Id { get; init; }
    public Guid IdRol { get; init; }
    public required string Nombre { get; init; }
    public bool Activo { get; init; }

    /// <summary>Lista en JSON.</summary>
    public required string Permisos { get; init; }

    public Guid IdAutor { get; init; }
    public DateTimeOffset Fecha { get; init; }
}

public sealed class RolConfiguration :
    IEntityTypeConfiguration<RolCatalogoModel>,
    IEntityTypeConfiguration<RolEmpleadoModel>,
    IEntityTypeConfiguration<PermisosRolModel>
{
    public void Configure(EntityTypeBuilder<RolCatalogoModel> tabla)
    {
        tabla.ToTable("roles_catalogo");
        tabla.Property(r => r.Id).HasColumnName("id");
        tabla.Property(r => r.Nombre).HasColumnName("nombre").HasMaxLength(50).IsUnicode(false);
        tabla.Property(r => r.RolBase).HasColumnName("rol_base").HasConversion<string>().HasMaxLength(20).IsUnicode(false);
        tabla.Property(r => r.Activo).HasColumnName("activo");
    }

    public void Configure(EntityTypeBuilder<RolEmpleadoModel> tabla)
    {
        tabla.ToTable("roles_empleados");
        tabla.Property(r => r.Id).HasColumnName("id");
        tabla.Property(r => r.IdEmpleado).HasColumnName("id_empleado");
        tabla.Property(r => r.IdRol).HasColumnName("id_rol");
    }

    public void Configure(EntityTypeBuilder<PermisosRolModel> tabla)
    {
        tabla.ToTable("permisos_rol");
        tabla.Property(p => p.Id).HasColumnName("id");
        tabla.Property(p => p.IdRol).HasColumnName("id_rol");
        tabla.Property(p => p.Nombre).HasColumnName("nombre").HasMaxLength(50).IsUnicode(false);
        tabla.Property(p => p.Activo).HasColumnName("activo");
        tabla.Property(p => p.Permisos).HasColumnName("permisos");
        tabla.Property(p => p.IdAutor).HasColumnName("id_autor");
        tabla.Property(p => p.Fecha).HasColumnName("fecha");

        // Para que EF guarde un rol nuevo antes que su historial.
        tabla.HasOne<RolCatalogoModel>().WithMany().HasForeignKey(p => p.IdRol);
    }
}
