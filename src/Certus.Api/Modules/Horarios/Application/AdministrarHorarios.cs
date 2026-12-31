using System.Globalization;
using Certus.Api.Modules.Horarios.Domain;
using Certus.Api.Shared;

namespace Certus.Api.Modules.Horarios.Application;

/// <param name="Dia">De 1 (lunes) a 7 (domingo).</param>
/// <param name="Salida">Si es menor que la entrada, termina al día siguiente.</param>
/// <param name="DescansoCuenta">La persona no puede salir en su descanso, así que es tiempo trabajado.</param>
public sealed record DiaDto(int Dia, string Entrada, string Salida, int MinutosDescanso, bool DescansoCuenta)
{
    public static DiaDto De(DayOfWeek dia, Jornada jornada) => new(
        dia.Numero(),
        Horas.Texto(jornada.Entrada),
        Horas.Texto(jornada.Salida),
        jornada.MinutosDescanso,
        jornada.DescansoCuenta);
}

/// <param name="Dias">Un día que no aparece es de descanso.</param>
/// <param name="Avisos">Condiciones de la ley que RH debe revisar.</param>
public sealed record VersionDto(
    DateOnly Desde, IReadOnlyList<DiaDto> Dias, decimal HorasSemana, IReadOnlyList<string> Avisos)
{
    public static VersionDto De(DiasDeHorario version, DateOnly hoy) => new(
        version.Desde,
        [.. version.Dias.OrderBy(dia => dia.Key.Numero()).Select(dia => DiaDto.De(dia.Key, dia.Value))],
        Horas.De(version.MinutosPorSemana),
        [
            // El último día de la lista repite el lunes.
            .. LimitesDeJornada.Avisos(version.Semana(version.Desde > hoy ? version.Desde : hoy), new HashSet<DateOnly>())
                .Select(TextoDeAviso.De).Distinct(),
        ]);
}

/// <param name="Versiones">En orden de fecha; cada una rige hasta que empieza la siguiente.</param>
public sealed record HorarioDto(Guid Id, string Nombre, bool Activo, IReadOnlyList<VersionDto> Versiones)
{
    public static HorarioDto De(Horario horario, DateOnly hoy) => new(
        horario.Id, horario.Nombre, horario.Activo, [.. horario.Versiones.Select(version => VersionDto.De(version, hoy))]);
}

public static class Horas
{
    public static decimal De(int minutos) => Math.Round(minutos / 60m, 2);

    public static string Texto(TimeOnly hora) => hora.ToString("HH:mm", CultureInfo.InvariantCulture);
}

public sealed class AdministrarHorarios(IHorarios horarios, TimeProvider reloj)
{
    public async Task<IReadOnlyList<HorarioDto>> Listar(CancellationToken cancelacion) =>
        [.. (await horarios.Listar(cancelacion)).Select(Dto)];

    public async Task<HorarioDto> Crear(string nombre, DiasDeHorario dias, CancellationToken cancelacion)
    {
        var horario = Horario.Nuevo(nombre, dias, reloj.Hoy());
        await horarios.Crear(horario, cancelacion);
        return Dto(horario);
    }

    /// <summary>Null conserva el valor.</summary>
    public async Task<HorarioDto> Editar(Guid id, string? nombre, bool? activo, CancellationToken cancelacion)
    {
        await horarios.Editar(id, nombre, activo, cancelacion);
        return Dto(await horarios.Exigir(id, cancelacion));
    }

    private HorarioDto Dto(Horario horario) => HorarioDto.De(horario, reloj.Hoy());
}

public static class HorarioExistente
{
    /// <exception cref="HorarioNoEncontradoException">No existe.</exception>
    public static async Task<Horario> Exigir(this IHorarios horarios, Guid id, CancellationToken cancelacion) =>
        await horarios.Buscar(id, cancelacion) ?? throw new HorarioNoEncontradoException(id);
}
