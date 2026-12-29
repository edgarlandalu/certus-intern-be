using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Certus.Api.Modules.Empleados.Infrastructure;

/// <summary>Solo las columnas que C# usa hasta ahora.</summary>
public sealed class EmpleadoModel
{
    public const string Activo = "A";

    public Guid Id { get; init; }
    public string? Nombre { get; init; }
    public string? Paterno { get; init; }
    public string? Materno { get; init; }
    public string? Estatus { get; init; }
    public DateOnly? FechaNacimiento { get; init; }
}

public sealed class EmpleadoConfiguration : IEntityTypeConfiguration<EmpleadoModel>
{
    public void Configure(EntityTypeBuilder<EmpleadoModel> tabla)
    {
        tabla.ToTable("empleados");
        tabla.Property(e => e.Id).HasColumnName("id");
        tabla.Property(e => e.Nombre).HasColumnName("nombre").HasMaxLength(50).IsUnicode(false);
        tabla.Property(e => e.Paterno).HasColumnName("paterno").HasMaxLength(50).IsUnicode(false);
        tabla.Property(e => e.Materno).HasColumnName("materno").HasMaxLength(50).IsUnicode(false);
        tabla.Property(e => e.Estatus).HasColumnName("estatus").HasMaxLength(1).IsUnicode(false);
        tabla.Property(e => e.FechaNacimiento).HasColumnName("fecha_nacimiento");
    }
}
