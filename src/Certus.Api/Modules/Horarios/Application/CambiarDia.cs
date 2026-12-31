using Certus.Api.Modules.Horarios.Domain;
using Certus.Api.Shared;

namespace Certus.Api.Modules.Horarios.Application;

public sealed record CambioDto(
    Guid IdEmpleado,
    DateOnly Fecha,
    bool Descansa,
    string? Entrada,
    string? Salida,
    int? MinutosDescanso,
    bool? DescansoCuenta,
    IReadOnlyList<string> Avisos);

/// <summary>Cambia un solo día de una persona, sin tocar su horario.</summary>
public sealed class CambiarDia(
    IAsignaciones asignaciones,
    PersonasACargo personasACargo,
    AvisosDePersona avisosDePersona,
    ITransacciones transacciones,
    TimeProvider reloj)
{
    public async Task<CambioDto> Guardar(
        Guid idUsuario, Guid idEmpleado, CambioDeDia cambio, string motivo, CancellationToken cancelacion)
    {
        var (idAutor, personas) = await personasACargo.Exigir(idUsuario, [idEmpleado], cancelacion);
        personas[idEmpleado].ExigirActiva();
        var vigente = new HorarioVigente([], []);
        await transacciones.Ejecutar(
            async () =>
            {
                await asignaciones.BloquearPersonas([idEmpleado, idAutor], cancelacion);
                vigente = (await asignaciones.DePersonas([idEmpleado], cancelacion))[idEmpleado].Con(cambio, reloj.Hoy());
                var rastro = new Rastro(motivo, Acuerdo: null, idAutor, reloj.GetUtcNow());
                await asignaciones.GuardarCambio(idEmpleado, cambio, rastro, cancelacion);
            },
            cancelacion);

        var avisos = await avisosDePersona.De(
            new Dictionary<Guid, HorarioVigente> { [idEmpleado] = vigente }, cambio.Fecha, cambio.Fecha, cancelacion);
        var jornada = cambio.Jornada;
        return new CambioDto(
            idEmpleado,
            cambio.Fecha,
            Descansa: jornada is null,
            jornada is null ? null : Horas.Texto(jornada.Entrada),
            jornada is null ? null : Horas.Texto(jornada.Salida),
            jornada?.MinutosDescanso,
            jornada?.DescansoCuenta,
            avisos[idEmpleado]);
    }

    /// <summary>Ese día vuelve a regir su horario.</summary>
    public async Task Quitar(
        Guid idUsuario, Guid idEmpleado, DateOnly fecha, string motivo, CancellationToken cancelacion)
    {
        var (idAutor, _) = await personasACargo.Exigir(idUsuario, [idEmpleado], cancelacion);
        await transacciones.Ejecutar(
            async () =>
            {
                await asignaciones.BloquearPersonas([idEmpleado, idAutor], cancelacion);
                (await asignaciones.DePersonas([idEmpleado], cancelacion))[idEmpleado].SinCambio(fecha, reloj.Hoy());
                var borrado = new Borrado(idAutor, reloj.GetUtcNow(), motivo);
                await asignaciones.BorrarCambio(idEmpleado, fecha, borrado, cancelacion);
            },
            cancelacion);
    }
}
