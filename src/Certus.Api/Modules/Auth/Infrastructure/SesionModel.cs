using Certus.Api.Modules.Usuarios.Infrastructure;
using Certus.Api.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Certus.Api.Modules.Auth.Infrastructure;

public sealed class SesionModel
{
    public required string TokenHash { get; init; }
    public Guid IdUsuario { get; init; }
    public DateTimeOffset Creacion { get; init; }
    public DateTimeOffset Vencimiento { get; init; }
}

public sealed class SesionConfiguration : IEntityTypeConfiguration<SesionModel>
{
    public void Configure(EntityTypeBuilder<SesionModel> tabla)
    {
        tabla.ToTable("sesiones");
        tabla.HasKey(s => s.TokenHash);
        tabla.Property(s => s.TokenHash).HasColumnName("token_hash").HasMaxLength(64).IsUnicode(false);
        tabla.Property(s => s.IdUsuario).HasColumnName("id_usuario");
        tabla.Property(s => s.Creacion).HasColumnName("creacion");
        tabla.Property(s => s.Vencimiento).HasColumnName("vencimiento");
        tabla.Referencia(typeof(UsuarioModel), nameof(SesionModel.IdUsuario), DeleteBehavior.Cascade);
        tabla.HasIndex(s => s.IdUsuario).HasDatabaseName("ix_sesiones_id_usuario");
        tabla.HasIndex(s => s.Vencimiento).HasDatabaseName("ix_sesiones_vencimiento");
    }
}
