using Certus.Api.Modules.Empleados.Domain;
using Certus.Api.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Certus.Api.Modules.Horarios.Infrastructure;

public sealed class HorarioModel
{
    public Guid Id { get; init; }
    public required string Nombre { get; init; }
    public bool Activo { get; init; }
}

/// <summary>Un día de trabajo desde una fecha. Un día sin fila en esa versión es de descanso.</summary>
public sealed class HorarioDiaModel
{
    public Guid Id { get; init; }
    public Guid IdHorario { get; init; }
    public DateOnly Desde { get; init; }

    /// <summary>De 1 (lunes) a 7 (domingo).</summary>
    public int DiaSemana { get; init; }

    public TimeOnly Entrada { get; init; }
    public TimeOnly Salida { get; init; }
    public int MinutosDescanso { get; init; }
    public bool DescansoCuenta { get; init; }
}

public sealed class AsignacionHorarioModel
{
    public Guid Id { get; init; }
    public Guid IdEmpleado { get; init; }
    public Guid IdHorario { get; init; }
    public DateOnly Desde { get; init; }

    /// <summary>Null si es fija.</summary>
    public DateOnly? Hasta { get; init; }

    public required string Motivo { get; init; }

    /// <summary>Dónde consta el acuerdo con la persona, como una cláusula de su contrato.</summary>
    public string? Acuerdo { get; init; }

    public Guid IdAutor { get; init; }
    public DateTimeOffset CreadaEn { get; init; }
}

/// <summary>Cambio de un solo día. Sin horas, la persona descansa.</summary>
public sealed class CambioHorarioModel
{
    public Guid Id { get; init; }
    public Guid IdEmpleado { get; init; }
    public DateOnly Fecha { get; init; }
    public TimeOnly? Entrada { get; init; }
    public TimeOnly? Salida { get; init; }
    public int? MinutosDescanso { get; init; }
    public bool? DescansoCuenta { get; init; }
    public required string Motivo { get; init; }
    public Guid IdAutor { get; init; }
    public DateTimeOffset CreadoEn { get; init; }
}

public sealed class HorarioConfiguration :
    IEntityTypeConfiguration<HorarioModel>,
    IEntityTypeConfiguration<HorarioDiaModel>,
    IEntityTypeConfiguration<AsignacionHorarioModel>,
    IEntityTypeConfiguration<CambioHorarioModel>
{
    public void Configure(EntityTypeBuilder<HorarioModel> tabla)
    {
        tabla.ToTable("horarios");
        tabla.Property(h => h.Id).HasColumnName("id");
        tabla.Property(h => h.Nombre).HasColumnName("nombre").HasMaxLength(100).IsUnicode(false);
        tabla.Property(h => h.Activo).HasColumnName("activo");
        tabla.HasIndex(h => h.Nombre).IsUnique().HasDatabaseName("uq_horarios_nombre");
    }

    public void Configure(EntityTypeBuilder<HorarioDiaModel> tabla)
    {
        tabla.ToTable("horario_dias");
        tabla.Property(d => d.Id).HasColumnName("id");
        tabla.Property(d => d.IdHorario).HasColumnName("id_horario");
        tabla.Property(d => d.Desde).HasColumnName("desde");
        tabla.Property(d => d.DiaSemana).HasColumnName("dia_semana");
        tabla.Property(d => d.Entrada).HasColumnName("entrada").HasPrecision(0);
        tabla.Property(d => d.Salida).HasColumnName("salida").HasPrecision(0);
        tabla.Property(d => d.MinutosDescanso).HasColumnName("minutos_descanso");
        tabla.Property(d => d.DescansoCuenta).HasColumnName("descanso_cuenta");
        tabla.Referencia(typeof(HorarioModel), nameof(HorarioDiaModel.IdHorario));
        tabla.HasIndex(d => new { d.IdHorario, d.Desde, d.DiaSemana }).IsUnique()
            .HasFilter(BorradoLogico.SoloActivos).HasDatabaseName("uq_horario_dias_dia");
        tabla.ConBorradoLogico(typeof(Empleado));
    }

    public void Configure(EntityTypeBuilder<AsignacionHorarioModel> tabla)
    {
        tabla.ToTable("asignaciones_horario");
        tabla.Property(a => a.Id).HasColumnName("id");
        tabla.Property(a => a.IdEmpleado).HasColumnName("id_empleado");
        tabla.Property(a => a.IdHorario).HasColumnName("id_horario");
        tabla.Property(a => a.Desde).HasColumnName("desde");
        tabla.Property(a => a.Hasta).HasColumnName("hasta");
        tabla.Property(a => a.Motivo).HasColumnName("motivo").HasMaxLength(255).IsUnicode(false);
        tabla.Property(a => a.Acuerdo).HasColumnName("acuerdo").HasMaxLength(255).IsUnicode(false);
        tabla.Property(a => a.IdAutor).HasColumnName("id_autor");
        tabla.Property(a => a.CreadaEn).HasColumnName("creada_en");
        tabla.Referencia(typeof(Empleado), nameof(AsignacionHorarioModel.IdEmpleado));
        tabla.Referencia(typeof(Empleado), nameof(AsignacionHorarioModel.IdAutor));
        tabla.Referencia(typeof(HorarioModel), nameof(AsignacionHorarioModel.IdHorario));
        tabla.HasIndex(a => a.IdEmpleado).HasDatabaseName("ix_asignaciones_horario_id_empleado");
        tabla.HasIndex(a => a.IdHorario).HasDatabaseName("ix_asignaciones_horario_id_horario");
        tabla.HasIndex(a => new { a.IdEmpleado, a.Desde }).IsUnique()
            .HasFilter($"[hasta] IS NULL AND {BorradoLogico.SoloActivos}").HasDatabaseName("uq_asignaciones_horario_fija");
        tabla.ConBorradoLogico(typeof(Empleado), conMotivo: true);
    }

    public void Configure(EntityTypeBuilder<CambioHorarioModel> tabla)
    {
        tabla.ToTable("cambios_horario");
        tabla.Property(c => c.Id).HasColumnName("id");
        tabla.Property(c => c.IdEmpleado).HasColumnName("id_empleado");
        tabla.Property(c => c.Fecha).HasColumnName("fecha");
        tabla.Property(c => c.Entrada).HasColumnName("entrada").HasPrecision(0);
        tabla.Property(c => c.Salida).HasColumnName("salida").HasPrecision(0);
        tabla.Property(c => c.MinutosDescanso).HasColumnName("minutos_descanso");
        tabla.Property(c => c.DescansoCuenta).HasColumnName("descanso_cuenta");
        tabla.Property(c => c.Motivo).HasColumnName("motivo").HasMaxLength(255).IsUnicode(false);
        tabla.Property(c => c.IdAutor).HasColumnName("id_autor");
        tabla.Property(c => c.CreadoEn).HasColumnName("creado_en");
        tabla.Referencia(typeof(Empleado), nameof(CambioHorarioModel.IdEmpleado));
        tabla.Referencia(typeof(Empleado), nameof(CambioHorarioModel.IdAutor));
        tabla.HasIndex(c => new { c.IdEmpleado, c.Fecha }).IsUnique()
            .HasFilter(BorradoLogico.SoloActivos).HasDatabaseName("uq_cambios_horario_dia");
        tabla.ConBorradoLogico(typeof(Empleado), conMotivo: true);
    }
}
