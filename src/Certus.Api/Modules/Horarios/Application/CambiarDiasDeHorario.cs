using Certus.Api.Modules.Horarios.Domain;
using Certus.Api.Shared;

namespace Certus.Api.Modules.Horarios.Application;

/// <summary>Cambia los días de un horario para todos los que lo tienen, si cada uno sigue cumpliendo la ley.</summary>
public sealed class CambiarDiasDeHorario(
    IHorarios horarios,
    IAsignaciones asignaciones,
    IPersonal personal,
    ITransacciones transacciones,
    TimeProvider reloj)
{
    public async Task<HorarioDto> Ejecutar(
        Guid idUsuario, Guid id, DiasDeHorario dias, CancellationToken cancelacion)
    {
        var usuario = await personal.Usuario(idUsuario, cancelacion);
        Horario? cambiado = null;
        await transacciones.Ejecutar(
            async () =>
            {
                await horarios.Bloquear(id, cancelacion);
                cambiado = (await horarios.Exigir(id, cancelacion)).ConDias(dias, reloj.Hoy());
                await ExigirQueQuepa(usuario, cambiado, dias.Desde, cancelacion);
                await horarios.GuardarDias(
                    id, dias, new Borrado(usuario.IdEmpleado, reloj.GetUtcNow()), cancelacion);
            },
            cancelacion);
        return HorarioDto.De(cambiado!, reloj.Hoy());
    }

    private async Task ExigirQueQuepa(
        UsuarioActual usuario, Horario horario, DateOnly desde, CancellationToken cancelacion)
    {
        var ids = await asignaciones.PersonasCon([horario.Id], cancelacion);
        var personas = await personal.Buscar(ids, cancelacion);

        // Al guardar, la base bloquea también a quien hace el cambio: se toma aquí para respetar el orden.
        await asignaciones.BloquearPersonas([.. ids, usuario.IdEmpleado], cancelacion);
        var vigentes = await asignaciones.DePersonas(ids, cancelacion);
        if (vigentes.TryGetValue(usuario.IdEmpleado, out var propio) && propio.Usa(horario.Id, desde))
        {
            throw new HorarioPropioException();
        }

        var rechazos = new Rechazos();
        foreach (var persona in personas.Values.Where(persona => persona.Activa).OrderBy(persona => persona.Nombre))
        {
            rechazos.Intentar(
                usuario.Alcanza(persona) ? persona.Nombre : "Una persona de otra área",
                () => vigentes[persona.Id].ExigirCon(horario.Id, horario.Versiones, desde, reloj.Hoy()));
        }

        rechazos.Lanzar();
    }
}
