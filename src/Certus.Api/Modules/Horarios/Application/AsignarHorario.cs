using Certus.Api.Modules.Horarios.Domain;
using Certus.Api.Shared;

namespace Certus.Api.Modules.Horarios.Application;

/// <param name="Hasta">Null si es fija.</param>
public sealed record NuevaAsignacion(
    Guid IdHorario, IReadOnlyList<Guid> Empleados, DateOnly Desde, DateOnly? Hasta, string Motivo, string? Acuerdo);

/// <param name="Avisos">Condiciones de la ley en su primer mes.</param>
public sealed record AsignacionDto(
    Guid Id, Guid IdEmpleado, Guid IdHorario, DateOnly Desde, DateOnly? Hasta, IReadOnlyList<string> Avisos);

/// <summary>Los bloqueos se toman siempre en este orden: el horario y después las personas.</summary>
public sealed class AsignarHorario(
    IHorarios horarios,
    IAsignaciones asignaciones,
    PersonasACargo personasACargo,
    AvisosDePersona avisosDePersona,
    ITransacciones transacciones,
    TimeProvider reloj)
{
    /// <summary>Asigna a todas las personas o, si una no puede, a ninguna.</summary>
    public async Task<IReadOnlyList<AsignacionDto>> Ejecutar(
        Guid idUsuario, NuevaAsignacion pedida, CancellationToken cancelacion)
    {
        var (idAutor, personas) = await personasACargo.Exigir(idUsuario, pedida.Empleados, cancelacion);
        var vigentes = new Dictionary<Guid, HorarioVigente>();
        var nuevas = new Dictionary<Guid, Asignacion>();
        await transacciones.Ejecutar(
            async () =>
            {
                await horarios.Bloquear(pedida.IdHorario, cancelacion);
                var horario = await horarios.Exigir(pedida.IdHorario, cancelacion);
                if (!horario.Activo)
                {
                    throw new HorarioInvalidoException("El horario está desactivado");
                }

                // Al guardar, la base bloquea también a quien asigna: se toma aquí para respetar el orden.
                await asignaciones.BloquearPersonas([.. pedida.Empleados, idAutor], cancelacion);
                var actuales = await asignaciones.DePersonas(pedida.Empleados, cancelacion);
                var rechazos = new Rechazos();
                foreach (var id in pedida.Empleados)
                {
                    rechazos.Intentar(personas[id].Nombre, () =>
                    {
                        personas[id].ExigirActiva();
                        nuevas[id] = new Asignacion(
                            Guid.NewGuid(), horario.Id, horario.Versiones, pedida.Desde, pedida.Hasta);
                        vigentes[id] = actuales[id].Con(nuevas[id], personas[id].Alta, reloj.Hoy());
                    });
                }

                rechazos.Lanzar();
                var rastro = new Rastro(pedida.Motivo, pedida.Acuerdo, idAutor, reloj.GetUtcNow());
                await asignaciones.Agregar(nuevas, rastro, cancelacion);
            },
            cancelacion);

        var avisos = await avisosDePersona.De(vigentes, pedida.Desde, pedida.Hasta, cancelacion);
        return [.. pedida.Empleados.Select(id => Dto(id, nuevas[id], avisos[id]))];
    }

    public async Task<AsignacionDto> MoverFinal(
        Guid idUsuario, Guid id, DateOnly hasta, CancellationToken cancelacion)
    {
        var (idEmpleado, vigente) = await Modificar(
            idUsuario,
            id,
            actual => actual.ConFinal(id, hasta, reloj.Hoy()),
            _ => asignaciones.MoverFinal(id, hasta, cancelacion),
            cancelacion);
        var movida = vigente.Asignaciones.Single(asignacion => asignacion.Id == id);
        var avisos = await avisosDePersona.De(
            new Dictionary<Guid, HorarioVigente> { [idEmpleado] = vigente }, movida.Desde, hasta, cancelacion);
        return Dto(idEmpleado, movida, avisos[idEmpleado]);
    }

    /// <returns>La persona que la tenía.</returns>
    public async Task<Guid> Borrar(Guid idUsuario, Guid id, string motivo, CancellationToken cancelacion) =>
        (await Modificar(
            idUsuario,
            id,
            actual => actual.Sin(id, reloj.Hoy()),
            idAutor => asignaciones.Borrar(id, new Borrado(idAutor, reloj.GetUtcNow(), motivo), cancelacion),
            cancelacion)).IdEmpleado;

    private async Task<(Guid IdEmpleado, HorarioVigente Vigente)> Modificar(
        Guid idUsuario,
        Guid id,
        Func<HorarioVigente, HorarioVigente> cambiar,
        Func<Guid, Task> guardar,
        CancellationToken cancelacion)
    {
        if (await asignaciones.Buscar(id, cancelacion) is not var (idEmpleado, idHorario))
        {
            throw new AsignacionNoEncontradaException(id);
        }

        Guid idAutor;
        try
        {
            (idAutor, _) = await personasACargo.Exigir(idUsuario, [idEmpleado], cancelacion);
        }
        catch (PersonaNoEncontradaException) // No revela de quién es.
        {
            throw new AsignacionNoEncontradaException(id);
        }

        HorarioVigente? cambiado = null;
        await transacciones.Ejecutar(
            async () =>
            {
                await horarios.Bloquear(idHorario, cancelacion);
                await asignaciones.BloquearPersonas([idEmpleado, idAutor], cancelacion);
                var actual = (await asignaciones.DePersonas([idEmpleado], cancelacion))[idEmpleado];
                if (actual.Asignaciones.All(asignacion => asignacion.Id != id)) // La borraron después de buscarla.
                {
                    throw new AsignacionNoEncontradaException(id);
                }

                cambiado = cambiar(actual);
                await guardar(idAutor);
            },
            cancelacion);
        return (idEmpleado, cambiado!);
    }

    private static AsignacionDto Dto(Guid idEmpleado, Asignacion asignacion, IReadOnlyList<string> avisos) =>
        new(asignacion.Id, idEmpleado, asignacion.IdHorario, asignacion.Desde, asignacion.Hasta, avisos);
}
