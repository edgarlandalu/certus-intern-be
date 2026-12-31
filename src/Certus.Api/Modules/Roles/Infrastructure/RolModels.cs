using Certus.Api.Modules.Empleados.Domain;
using Certus.Api.Modules.Roles.Domain;
using Certus.Api.Shared;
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
        tabla.HasIndex(r => r.Nombre).IsUnique().HasDatabaseName("uq_roles_catalogo_nombre");
    }

    public void Configure(EntityTypeBuilder<RolEmpleadoModel> tabla)
    {
        tabla.ToTable("roles_empleados");
        tabla.Property(r => r.Id).HasColumnName("id");
        tabla.Property(r => r.IdEmpleado).HasColumnName("id_empleado");
        tabla.Property(r => r.IdRol).HasColumnName("id_rol");
        tabla.Referencia(typeof(Empleado), nameof(RolEmpleadoModel.IdEmpleado), DeleteBehavior.Cascade);
        tabla.Referencia(typeof(RolCatalogoModel), nameof(RolEmpleadoModel.IdRol));
        tabla.HasIndex(r => r.IdEmpleado).IsUnique()
            .HasFilter(BorradoLogico.SoloActivos).HasDatabaseName("uq_roles_empleados_id_empleado");
        tabla.ConBorradoLogico(typeof(Empleado));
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
        tabla.Referencia(typeof(RolCatalogoModel), nameof(PermisosRolModel.IdRol));
        tabla.Referencia(typeof(Empleado), nameof(PermisosRolModel.IdAutor));
        tabla.HasIndex(p => p.IdRol).HasDatabaseName("ix_permisos_rol_id_rol");
    }
}
