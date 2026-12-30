namespace Certus.Api.Modules.Vacaciones.Domain;

public enum EstatusSolicitud
{
    PENDIENTE,
    APROBADA,
    RECHAZADA,
    CANCELADA,
}

public enum EstatusAprobacion
{
    PENDIENTE,
    APROBADA,
    RECHAZADA,
}

/// <summary>Paso de la ruta. Guarda el nivel que aprueba, no la persona: así no se detiene si cambia de puesto.</summary>
public sealed record Aprobacion(
    Guid Id,
    int Orden,
    NivelAprobacion Nivel,
    EstatusAprobacion Estatus = EstatusAprobacion.PENDIENTE,
    Guid? IdAprobador = null,
    string? Motivo = null,
    DateTimeOffset? ResueltaEn = null);

/// <summary>De vacaciones o, si tiene motivo, de un permiso.</summary>
public sealed record Solicitud
{
    public required Guid Id { get; init; }
    public required Guid IdEmpleado { get; init; }
    public required DateOnly FechaInicio { get; init; }

    /// <summary>Último día, inclusive.</summary>
    public required DateOnly FechaFin { get; init; }

    /// <summary>Laborables.</summary>
    public required int Dias { get; init; }

    public required DateTimeOffset CreadaEn { get; init; }
    public EstatusSolicitud Estatus { get; init; }
    public string? Comentario { get; init; }
    public Guid? IdMotivo { get; init; }
    // Una lista y no [], porque EF agrega aquí los pasos que lee.
    public IReadOnlyList<Aprobacion> Aprobaciones { get; init; } = new List<Aprobacion>();

    public bool EsPermiso => IdMotivo is not null;

    public bool OcupaFechas => Estatus is EstatusSolicitud.PENDIENTE or EstatusSolicitud.APROBADA;

    public Aprobacion? PasoActual => Estatus is EstatusSolicitud.PENDIENTE
        ? Aprobaciones.Where(paso => paso.Estatus is EstatusAprobacion.PENDIENTE).MinBy(paso => paso.Orden)
        : null;

    public bool SeEncima(DateOnly inicio, DateOnly fin) => OcupaFechas && FechaInicio <= fin && inicio <= FechaFin;

    /// <summary>Con el último paso queda aprobada la solicitud.</summary>
    public Solicitud Aprobar(Guid idAprobador, DateTimeOffset ahora)
    {
        var resuelta = ResolverPaso(EstatusAprobacion.APROBADA, idAprobador, motivo: null, ahora);
        return resuelta.PasoActual is null ? resuelta with { Estatus = EstatusSolicitud.APROBADA } : resuelta;
    }

    public Solicitud Rechazar(Guid idAprobador, string motivo, DateTimeOffset ahora) =>
        ResolverPaso(EstatusAprobacion.RECHAZADA, idAprobador, motivo, ahora) with
        {
            Estatus = EstatusSolicitud.RECHAZADA,
        };

    public Solicitud Cancelar() => OcupaFechas
        ? this with { Estatus = EstatusSolicitud.CANCELADA }
        : throw new SolicitudNoDisponibleException();

    private Solicitud ResolverPaso(
        EstatusAprobacion estatus, Guid idAprobador, string? motivo, DateTimeOffset ahora)
    {
        var actual = PasoActual ?? throw new SolicitudNoDisponibleException();
        var resuelto = actual with
        {
            Estatus = estatus, IdAprobador = idAprobador, Motivo = motivo, ResueltaEn = ahora,
        };
        return this with { Aprobaciones = [.. Aprobaciones.Select(paso => paso == actual ? resuelto : paso)] };
    }
}
