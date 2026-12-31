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
        dia.Numero(), Hora(jornada.Entrada), Hora(jornada.Salida), jornada.MinutosDescanso, jornada.DescansoCuenta);

    private static string Hora(TimeOnly hora) => hora.ToString("HH:mm", CultureInfo.InvariantCulture);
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

/// <param name="HorasSemana">De su semana más larga en ese año.</param>
public sealed record HorarioExcedidoDto(Guid Id, string Nombre, bool Activo, decimal HorasSemana, decimal MaximoSemanal);

public static class Horas
{
    public static decimal De(int minutos) => Math.Round(minutos / 60m, 2);
}

public sealed class AdministrarHorarios(IHorarios horarios, ITransacciones transacciones, TimeProvider reloj)
{
    public async Task<IReadOnlyList<HorarioDto>> Listar(CancellationToken cancelacion) =>
        [.. (await horarios.Listar(cancelacion)).Select(Dto)];

    /// <summary>Los que pasan del máximo semanal de ese año, para corregirlos antes de que empiece.</summary>
    public async Task<IReadOnlyList<HorarioExcedidoDto>> ExcedidosEn(int anio, CancellationToken cancelacion)
    {
        var maximo = LimitesDeJornada.MaximoSemanal(anio);
        return
        [
            .. from horario in await horarios.Listar(cancelacion)
               let minutos = horario.MinutosPorSemanaEn(anio)
               where minutos > maximo
               select new HorarioExcedidoDto(
                   horario.Id, horario.Nombre, horario.Activo, Horas.De(minutos), Horas.De(maximo)),
        ];
    }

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
        return Dto(await Existente(id, cancelacion));
    }

    public async Task<HorarioDto> CambiarDias(Guid id, DiasDeHorario dias, CancellationToken cancelacion)
    {
        Horario? cambiado = null;
        await transacciones.Ejecutar(
            async () =>
            {
                await horarios.Bloquear(id, cancelacion);
                cambiado = (await Existente(id, cancelacion)).ConDias(dias, reloj.Hoy());
                await horarios.GuardarDias(id, dias, cancelacion);
            },
            cancelacion);
        return Dto(cambiado!);
    }

    private HorarioDto Dto(Horario horario) => HorarioDto.De(horario, reloj.Hoy());

    private async Task<Horario> Existente(Guid id, CancellationToken cancelacion) =>
        await horarios.Buscar(id, cancelacion) ?? throw new HorarioNoEncontradoException(id);
}
