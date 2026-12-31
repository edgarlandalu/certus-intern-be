using Certus.Api.Modules.Vacaciones.Domain;
using Certus.Api.Shared;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Certus.Api.Modules.Vacaciones.Infrastructure;

public sealed class MotivosPermiso(CertusDbContext db) : IMotivosPermiso
{
    private DbSet<MotivoPermiso> Tabla => db.Set<MotivoPermiso>();

    private IQueryable<MotivoPermiso> ConTopes =>
        Tabla.AsNoTracking().Include(m => m.Topes.OrderBy(tope => tope.Anio));

    public async Task<IReadOnlyList<MotivoPermiso>> Listar(CancellationToken cancelacion) =>
        await ConTopes.OrderBy(m => m.Nombre).ToListAsync(cancelacion);

    public Task<MotivoPermiso?> Buscar(Guid id, CancellationToken cancelacion) =>
        ConTopes.SingleOrDefaultAsync(m => m.Id == id, cancelacion);

    public async Task Crear(MotivoPermiso motivo, CancellationToken cancelacion)
    {
        db.Add(motivo);
        try
        {
            await db.SaveChangesAsync(cancelacion);
        }
        catch (DbUpdateException error) when (error.InnerException is SqlException causa && causa.EsDuplicado())
        {
            throw new MotivoRepetidoException(motivo.Nombre);
        }
    }

    public async Task Editar(Guid id, string? nombre, bool? activo, CancellationToken cancelacion)
    {
        try
        {
            await Tabla.Where(m => m.Id == id).ExecuteUpdateAsync(
                fila => fila
                    .SetProperty(m => m.Nombre, m => nombre ?? m.Nombre)
                    .SetProperty(m => m.Activo, m => activo ?? m.Activo),
                cancelacion);
        }
        catch (SqlException error) when (error.EsDuplicado())
        {
            throw new MotivoRepetidoException(nombre!);
        }
    }

    public async Task GuardarTope(Guid idMotivo, TopePermiso tope, CancellationToken cancelacion)
    {
        // Dos primeros topes del mismo año a la vez se insertarían ambos.
        await db.Bloquear<MotivoPermiso>(
            m => m.Id == idMotivo, fila => fila.SetProperty(m => m.Activo, m => m.Activo), cancelacion);

        var reemplazados = await db.Set<TopePermiso>()
            .Where(t => EF.Property<Guid>(t, MotivoConfiguration.IdMotivo) == idMotivo && t.Anio == tope.Anio)
            .ExecuteUpdateAsync(
                fila => fila
                    .SetProperty(t => t.Periodo, tope.Periodo)
                    .SetProperty(t => t.DiasPorPeriodo, tope.DiasPorPeriodo)
                    .SetProperty(t => t.DiasPorSolicitud, tope.DiasPorSolicitud),
                cancelacion);
        if (reemplazados == 0)
        {
            db.Add(tope).Property(MotivoConfiguration.IdMotivo).CurrentValue = idMotivo;
            await db.SaveChangesAsync(cancelacion);
        }
    }
}

public sealed class MotivoConfiguration : IEntityTypeConfiguration<MotivoPermiso>, IEntityTypeConfiguration<TopePermiso>
{
    internal const string IdMotivo = "IdMotivo";

    public void Configure(EntityTypeBuilder<MotivoPermiso> tabla)
    {
        tabla.ToTable("motivos_permiso");
        tabla.Property(m => m.Id).HasColumnName("id").ValueGeneratedNever();
        tabla.Property(m => m.Nombre).HasColumnName("nombre").HasMaxLength(100).IsUnicode(false);
        tabla.Property(m => m.ConGoce).HasColumnName("con_goce");
        tabla.Property(m => m.Activo).HasColumnName("activo");
        tabla.HasMany(m => m.Topes).WithOne().HasForeignKey(IdMotivo).OnDelete(DeleteBehavior.NoAction);
        tabla.HasIndex(m => m.Nombre).IsUnique().HasDatabaseName("uq_motivos_permiso_nombre");
    }

    public void Configure(EntityTypeBuilder<TopePermiso> tabla)
    {
        tabla.ToTable("topes_permiso");
        tabla.Property<Guid>("Id").HasColumnName("id");
        tabla.HasKey("Id");
        tabla.Property<Guid>(IdMotivo).HasColumnName("id_motivo");
        tabla.Property(t => t.Anio).HasColumnName("anio");
        tabla.Property(t => t.Periodo).HasColumnName("periodo").HasConversion<string>().HasMaxLength(20).IsUnicode(false);
        tabla.Property(t => t.DiasPorPeriodo).HasColumnName("dias_por_periodo");
        tabla.Property(t => t.DiasPorSolicitud).HasColumnName("dias_por_solicitud");
        tabla.HasIndex(IdMotivo, nameof(TopePermiso.Anio)).IsUnique().HasDatabaseName("uq_topes_permiso_anio");
    }
}
