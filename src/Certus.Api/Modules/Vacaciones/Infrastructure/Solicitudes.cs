using Certus.Api.Modules.Empleados.Domain;
using Certus.Api.Modules.Vacaciones.Domain;
using Certus.Api.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Certus.Api.Modules.Vacaciones.Infrastructure;

public sealed class Solicitudes(CertusDbContext db) : ISolicitudes
{
    private IQueryable<Solicitud> ConPasos => db.Set<Solicitud>()
        .AsNoTracking()
        .Include(s => s.Aprobaciones.OrderBy(paso => paso.Orden));

    public Task BloquearEmpleado(Guid idEmpleado, CancellationToken cancelacion) =>
        db.Bloquear<Empleado>(
            e => e.Id == idEmpleado, fila => fila.SetProperty(e => e.Estatus, e => e.Estatus), cancelacion);

    public Task Crear(Solicitud solicitud, CancellationToken cancelacion)
    {
        db.Add(solicitud);
        return db.SaveChangesAsync(cancelacion);
    }

    public Task<Solicitud?> Buscar(Guid id, CancellationToken cancelacion) =>
        ConPasos.SingleOrDefaultAsync(s => s.Id == id, cancelacion);

    public async Task<IReadOnlyList<Solicitud>> DeEmpleado(Guid idEmpleado, CancellationToken cancelacion) =>
        await db.Set<Solicitud>().AsNoTracking().Where(s => s.IdEmpleado == idEmpleado).ToListAsync(cancelacion);

    public async Task<IReadOnlyList<Solicitud>> Pendientes(CancellationToken cancelacion) =>
        await Ordenadas(ConPasos.Where(s => s.Estatus == EstatusSolicitud.PENDIENTE)).ToListAsync(cancelacion);

    public Task<Listado<Solicitud>> Listar(
        FiltroSolicitudes filtro, Pagina pagina, CancellationToken cancelacion)
    {
        var (idEmpleado, estatus, desde, hasta, buscar, tipo) = filtro;
        var consulta = ConPasos;
        if (idEmpleado is not null)
        {
            consulta = consulta.Where(s => s.IdEmpleado == idEmpleado);
        }

        if (estatus is not null)
        {
            consulta = consulta.Where(s => s.Estatus == estatus);
        }

        if (desde is not null)
        {
            consulta = consulta.Where(s => s.FechaFin >= desde);
        }

        if (hasta is not null)
        {
            consulta = consulta.Where(s => s.FechaInicio <= hasta);
        }

        if (buscar is not null)
        {
            var conEseNombre = db.Set<Empleado>()
                .ConPalabras(buscar, e => (e.Nombre ?? "") + " " + (e.Paterno ?? "") + " " + (e.Materno ?? ""))
                .Select(e => e.Id);
            consulta = consulta.Where(s => conEseNombre.Contains(s.IdEmpleado));
        }

        if (tipo is not null)
        {
            var esPermiso = tipo is TipoSolicitud.PERMISO;
            consulta = consulta.Where(s => (s.IdMotivo != null) == esPermiso);
        }

        return Ordenadas(consulta).Paginar(pagina, cancelacion);
    }

    public async Task GuardarCambio(Solicitud anterior, Solicitud nueva, CancellationToken cancelacion)
    {
        ExigirCambio(await db.Set<Solicitud>()
            .Where(s => s.Id == anterior.Id && s.Estatus == anterior.Estatus)
            .ExecuteUpdateAsync(fila => fila.SetProperty(s => s.Estatus, nueva.Estatus), cancelacion));

        foreach (var paso in nueva.Aprobaciones.Except(anterior.Aprobaciones))
        {
            ExigirCambio(await db.Set<Aprobacion>()
                .Where(p => p.Id == paso.Id && p.Estatus == EstatusAprobacion.PENDIENTE)
                .ExecuteUpdateAsync(
                    fila => fila
                        .SetProperty(p => p.Estatus, paso.Estatus)
                        .SetProperty(p => p.IdAprobador, paso.IdAprobador)
                        .SetProperty(p => p.Motivo, paso.Motivo)
                        .SetProperty(p => p.ResueltaEn, paso.ResueltaEn),
                    cancelacion));
        }
    }

    private static void ExigirCambio(int filas)
    {
        if (filas == 0)
        {
            throw new SolicitudNoDisponibleException();
        }
    }

    private static IOrderedQueryable<Solicitud> Ordenadas(IQueryable<Solicitud> consulta) =>
        consulta.OrderByDescending(s => s.CreadaEn).ThenBy(s => s.Id);
}

public sealed class SolicitudConfiguration : IEntityTypeConfiguration<Solicitud>, IEntityTypeConfiguration<Aprobacion>
{
    private const string IdSolicitud = "IdSolicitud";

    public void Configure(EntityTypeBuilder<Solicitud> tabla)
    {
        tabla.ToTable("solicitudes_vacaciones");
        tabla.Property(s => s.Id).HasColumnName("id").ValueGeneratedNever();
        tabla.Property(s => s.IdEmpleado).HasColumnName("id_empleado");
        tabla.Property(s => s.FechaInicio).HasColumnName("fecha_inicio");
        tabla.Property(s => s.FechaFin).HasColumnName("fecha_fin");
        tabla.Property(s => s.Dias).HasColumnName("dias");
        tabla.Property(s => s.CreadaEn).HasColumnName("creada_en");
        tabla.Property(s => s.Estatus).HasColumnName("estatus").HasConversion<string>().HasMaxLength(20).IsUnicode(false);
        tabla.Property(s => s.Comentario).HasColumnName("comentario").HasMaxLength(255).IsUnicode(false);
        tabla.Property(s => s.IdMotivo).HasColumnName("id_motivo");
        tabla.Ignore(s => s.PasoActual);
        tabla.HasMany(s => s.Aprobaciones).WithOne().HasForeignKey(IdSolicitud).OnDelete(DeleteBehavior.NoAction);
        tabla.Referencia(typeof(Empleado), nameof(Solicitud.IdEmpleado));
        tabla.Referencia(typeof(MotivoPermiso), nameof(Solicitud.IdMotivo));
        tabla.HasIndex(s => s.IdEmpleado).HasDatabaseName("ix_solicitudes_vacaciones_id_empleado");
        tabla.HasIndex(s => s.Estatus).HasDatabaseName("ix_solicitudes_vacaciones_estatus");
    }

    public void Configure(EntityTypeBuilder<Aprobacion> tabla)
    {
        tabla.ToTable("aprobaciones_vacaciones");
        tabla.Property(p => p.Id).HasColumnName("id").ValueGeneratedNever();
        tabla.Property<Guid>(IdSolicitud).HasColumnName("id_solicitud");
        tabla.Property(p => p.Orden).HasColumnName("orden");
        tabla.Property(p => p.Nivel).HasColumnName("nivel").HasConversion<string>().HasMaxLength(20).IsUnicode(false);
        tabla.Property(p => p.Estatus).HasColumnName("estatus").HasConversion<string>().HasMaxLength(20).IsUnicode(false);
        tabla.Property(p => p.IdAprobador).HasColumnName("id_aprobador");
        tabla.Property(p => p.Motivo).HasColumnName("motivo").HasMaxLength(255).IsUnicode(false);
        tabla.Property(p => p.ResueltaEn).HasColumnName("resuelta_en");
        tabla.Referencia(typeof(Empleado), nameof(Aprobacion.IdAprobador));
        tabla.HasIndex(IdSolicitud, nameof(Aprobacion.Orden)).IsUnique().HasDatabaseName("uq_aprobaciones_vacaciones_orden");
    }
}
