using Certus.Api.Modules.Horarios.Domain;
using Certus.Api.Shared;

namespace Certus.Api.Modules.Horarios.Application;

/// <param name="Entrada">Null, igual que las demás horas, si descansa o no tiene horario.</param>
/// <param name="Ausencia">Vacaciones o permiso aprobados que incluyen ese día. No indica el motivo.</param>
public sealed record DiaDePersonaDto(
    DateOnly Fecha,
    OrigenHorario Origen,
    string? Entrada,
    string? Salida,
    int? MinutosDescanso,
    bool? DescansoCuenta,
    bool DescansoOficial,
    TipoAusencia? Ausencia);

/// <param name="Dias">De lunes a domingo.</param>
public sealed record SemanaDto(Guid Id, string Nombre, IReadOnlyList<DiaDePersonaDto> Dias);

/// <summary>El horario de las personas que alcanza un usuario, incluido el suyo.</summary>
public sealed class ConsultarHorarios(
    IPersonal personal, IAsignaciones asignaciones, IDescansosOficiales descansos, IAusencias ausencias)
{
    private const int MaximoDias = 62;
    private const int DiasPorSemana = 7;

    /// <exception cref="PersonaNoEncontradaException">No existe o está fuera de su alcance.</exception>
    public async Task<IReadOnlyList<DiaDePersonaDto>> DePersona(
        Guid idUsuario, Guid idEmpleado, DateOnly desde, DateOnly hasta, CancellationToken cancelacion)
    {
        if (hasta < desde)
        {
            throw new HorarioInvalidoException("La fecha final no puede ser anterior a la inicial");
        }

        if (hasta.DayNumber - desde.DayNumber >= MaximoDias)
        {
            throw new HorarioInvalidoException($"El rango máximo es de {MaximoDias} días");
        }

        await ExigirVisible(idUsuario, idEmpleado, cancelacion);
        return (await Dias([idEmpleado], desde, hasta, cancelacion))[idEmpleado];
    }

    /// <summary>La semana que incluye esa fecha, de las personas activas.</summary>
    public async Task<Listado<SemanaDto>> Semana(
        Guid idUsuario, DateOnly fecha, Guid? idDepartamento, Pagina pagina, CancellationToken cancelacion)
    {
        var lunes = fecha.Lunes();
        if (lunes.DayNumber > DateOnly.MaxValue.DayNumber - DiasPorSemana)
        {
            throw new HorarioInvalidoException("La semana está fuera del calendario");
        }

        var usuario = await personal.Usuario(idUsuario, cancelacion);
        var (personas, total) = await personal.ListarActivas(usuario, idDepartamento, pagina, cancelacion);
        var dias = await Dias(
            [.. personas.Select(persona => persona.Id)], lunes, lunes.AddDays(DiasPorSemana - 1), cancelacion);
        return new([.. personas.Select(persona => new SemanaDto(persona.Id, persona.Nombre, dias[persona.Id]))], total);
    }

    /// <exception cref="PersonaNoEncontradaException">No existe o está fuera de su alcance.</exception>
    public async Task<IReadOnlyList<AsignacionGuardada>> Asignaciones(
        Guid idUsuario, Guid idEmpleado, CancellationToken cancelacion)
    {
        await ExigirVisible(idUsuario, idEmpleado, cancelacion);
        return await asignaciones.Listar(idEmpleado, cancelacion);
    }

    private async Task ExigirVisible(Guid idUsuario, Guid idEmpleado, CancellationToken cancelacion)
    {
        var usuario = await personal.Usuario(idUsuario, cancelacion);
        var persona = (await personal.Buscar([idEmpleado], cancelacion)).GetValueOrDefault(idEmpleado);
        if (persona is null || !usuario.Ve(persona))
        {
            throw new PersonaNoEncontradaException(idEmpleado);
        }
    }

    private async Task<IReadOnlyDictionary<Guid, IReadOnlyList<DiaDePersonaDto>>> Dias(
        IReadOnlyCollection<Guid> idsEmpleado, DateOnly desde, DateOnly hasta, CancellationToken cancelacion)
    {
        var vigentes = await asignaciones.DePersonas(idsEmpleado, cancelacion);
        var oficiales = await descansos.Entre(desde, hasta, cancelacion);
        var suyas = (await ausencias.Aprobadas(idsEmpleado, desde, hasta, cancelacion)).ToLookup(a => a.IdEmpleado);
        return vigentes.ToDictionary(
            par => par.Key,
            IReadOnlyList<DiaDePersonaDto> (par) =>
                [.. par.Value.Entre(desde, hasta).Select(dia => Dto(dia, oficiales, suyas[par.Key]))]);
    }

    private static DiaDePersonaDto Dto(
        DiaDeHorario dia, IReadOnlySet<DateOnly> oficiales, IEnumerable<Ausencia> ausencias)
    {
        var jornada = dia.Jornada;
        return new(
            dia.Fecha,
            dia.Origen,
            jornada is null ? null : Horas.Texto(jornada.Entrada),
            jornada is null ? null : Horas.Texto(jornada.Salida),
            jornada?.MinutosDescanso,
            jornada?.DescansoCuenta,
            oficiales.Contains(dia.Fecha),
            ausencias.FirstOrDefault(ausencia => ausencia.Desde <= dia.Fecha && dia.Fecha <= ausencia.Hasta)?.Tipo);
    }
}
