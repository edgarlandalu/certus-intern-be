using Certus.Api.Modules.Vacaciones.Domain;

namespace Certus.Api.Modules.Vacaciones.Application;

public sealed record SaldoDto(int AniosServicio, IReadOnlyDictionary<int, int> PorAnio, int Apartados, int Disponibles)
{
    public static SaldoDto De(Saldo saldo) =>
        new(saldo.AniosServicio, saldo.PorAnio, saldo.Apartados, saldo.Disponibles);
}

public sealed record AprobacionDto(
    int Orden, NivelAprobacion Nivel, EstatusAprobacion Estatus, Guid? IdAprobador, string? Motivo, DateTime? ResueltaEn);

/// <param name="IdMotivo">Null en vacaciones.</param>
public sealed record SolicitudDto(
    Guid Id,
    Guid IdEmpleado,
    string NombreEmpleado,
    DateOnly FechaInicio,
    DateOnly FechaFin,
    int Dias,
    EstatusSolicitud Estatus,
    string? Comentario,
    Guid? IdMotivo,
    string? NombreMotivo,
    bool ConGoce,
    DateTime CreadaEn,
    IReadOnlyList<AprobacionDto> Aprobaciones);

/// <summary>Agrega a las solicitudes los nombres del empleado y del motivo.</summary>
public sealed class DetallarSolicitudes(IPlantilla plantilla, IMotivosPermiso motivos)
{
    public async Task<SolicitudDto> Ejecutar(Solicitud solicitud, CancellationToken cancelacion) =>
        (await Ejecutar([solicitud], cancelacion))[0];

    public async Task<IReadOnlyList<SolicitudDto>> Ejecutar(
        IReadOnlyList<Solicitud> solicitudes, CancellationToken cancelacion)
    {
        var empleados = await plantilla.Buscar([.. solicitudes.Select(s => s.IdEmpleado).Distinct()], cancelacion);
        var porId = (await motivos.Listar(cancelacion)).ToDictionary(motivo => motivo.Id);
        return [.. solicitudes.Select(s => Detallar(
            s, empleados.GetValueOrDefault(s.IdEmpleado), s.IdMotivo is { } id ? porId[id] : null))];
    }

    private static SolicitudDto Detallar(Solicitud solicitud, EmpleadoDeVacaciones? empleado, MotivoPermiso? motivo) =>
        new(
            solicitud.Id,
            solicitud.IdEmpleado,
            empleado?.Nombre ?? "",
            solicitud.FechaInicio,
            solicitud.FechaFin,
            solicitud.Dias,
            solicitud.Estatus,
            solicitud.Comentario,
            solicitud.IdMotivo,
            motivo?.Nombre,
            motivo?.ConGoce ?? true,
            solicitud.CreadaEn.UtcDateTime,
            [.. solicitud.Aprobaciones.Select(paso => new AprobacionDto(
                paso.Orden, paso.Nivel, paso.Estatus, paso.IdAprobador, paso.Motivo, paso.ResueltaEn?.UtcDateTime))]);
}
