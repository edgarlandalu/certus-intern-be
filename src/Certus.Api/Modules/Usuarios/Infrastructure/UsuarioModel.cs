using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Certus.Api.Modules.Usuarios.Infrastructure;

/// <summary>Solo las columnas que C# usa hasta ahora.</summary>
public sealed class UsuarioModel
{
    public Guid Id { get; init; }
    public required string Email { get; init; }
    public string? Estatus { get; init; }
    public Guid? IdEmpleado { get; init; }

    /// <summary>Null si la cuenta aún no puede entrar.</summary>
    public string? PasswordHash { get; init; }

    /// <summary>true si la contraseña la definió RH y la persona aún no la cambia.</summary>
    public bool? UsuarioNuevo { get; init; }
}

public sealed class UsuarioConfiguration : IEntityTypeConfiguration<UsuarioModel>
{
    public void Configure(EntityTypeBuilder<UsuarioModel> tabla)
    {
        tabla.ToTable("usuarios");
        tabla.Property(u => u.Id).HasColumnName("id");
        tabla.Property(u => u.Email).HasColumnName("email").HasMaxLength(254).IsUnicode(false);
        tabla.Property(u => u.Estatus).HasColumnName("estatus").HasMaxLength(1).IsUnicode(false);
        tabla.Property(u => u.IdEmpleado).HasColumnName("id_empleado");
        tabla.Property(u => u.PasswordHash).HasColumnName("password").HasMaxLength(255).IsUnicode(false);
        tabla.Property(u => u.UsuarioNuevo).HasColumnName("usuarioNuevo");
    }
}
