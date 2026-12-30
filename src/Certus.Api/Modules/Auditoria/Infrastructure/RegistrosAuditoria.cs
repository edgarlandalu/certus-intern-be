using Certus.Api.Modules.Auditoria.Application;
using Certus.Api.Modules.Auditoria.Domain;
using Certus.Api.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Certus.Api.Modules.Auditoria.Infrastructure;

public sealed class RegistrosAuditoria(CertusDbContext db) : IRegistrosAuditoria
{
    public Task Crear(RegistroAuditoria registro, CancellationToken cancelacion)
    {
        db.Add(registro);
        return db.SaveChangesAsync(cancelacion);
    }
}

public sealed class RegistroAuditoriaConfiguration : IEntityTypeConfiguration<RegistroAuditoria>
{
    public void Configure(EntityTypeBuilder<RegistroAuditoria> tabla)
    {
        tabla.ToTable("auditoria");
        tabla.Property(r => r.Id).HasColumnName("id").ValueGeneratedNever();
        tabla.Property(r => r.Fecha).HasColumnName("fecha");
        tabla.Property(r => r.Accion).HasColumnName("accion").HasMaxLength(50).IsUnicode(false);
        tabla.Property(r => r.IdAutor).HasColumnName("id_autor");
        tabla.Property(r => r.Registro).HasColumnName("registro").HasMaxLength(254).IsUnicode(false);
        tabla.Property(r => r.Campos).HasColumnName("campos"); // EF guarda la lista como JSON, igual que Python.
        tabla.Property(r => r.Ip).HasColumnName("ip").HasMaxLength(45).IsUnicode(false);
        tabla.HasIndex(r => r.Fecha).HasDatabaseName("ix_auditoria_fecha");
    }
}
