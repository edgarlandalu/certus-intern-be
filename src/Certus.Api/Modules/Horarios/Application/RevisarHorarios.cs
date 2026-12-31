using Certus.Api.Modules.Horarios.Domain;

namespace Certus.Api.Modules.Horarios.Application;

public sealed record PersonaDto(Guid Id, string Nombre);

/// <param name="HorasSemana">De su semana más larga en ese año.</param>
/// <param name="Empleados">Los del alcance de quien consulta que tendrán ese horario ese año.</param>
public sealed record HorarioExcedidoDto(
    Guid Id,
    string Nombre,
    bool Activo,
    decimal HorasSemana,
    decimal MaximoSemanal,
    IReadOnlyList<PersonaDto> Empleados);

/// <summary>Encuentra los horarios que pasan del máximo de un año, para corregirlos antes de que empiece.</summary>
public sealed class RevisarHorarios(IHorarios horarios, IAsignaciones asignaciones, IPersonal personal)
{
    public async Task<IReadOnlyList<HorarioExcedidoDto>> Ejecutar(
        Guid idUsuario, int anio, CancellationToken cancelacion)
    {
        var usuario = await personal.Usuario(idUsuario, cancelacion);
        var maximo = LimitesDeJornada.MaximoSemanal(anio);
        var excedidos = (await horarios.Listar(cancelacion))
            .Where(horario => horario.MinutosPorSemanaEn(anio) > maximo)
            .ToArray();

        var ids = await asignaciones.PersonasCon([.. excedidos.Select(horario => horario.Id)], cancelacion);
        var vigentes = await asignaciones.DePersonas(ids, cancelacion);
        var visibles = (await personal.Buscar(ids, cancelacion)).Values
            .Where(persona => persona.Activa && usuario.Alcanza(persona))
            .OrderBy(persona => persona.Nombre).ThenBy(persona => persona.Id)
            .ToArray();
        return
        [
            .. excedidos.Select(horario => new HorarioExcedidoDto(
                horario.Id,
                horario.Nombre,
                horario.Activo,
                Horas.De(horario.MinutosPorSemanaEn(anio)),
                Horas.De(maximo),
                [
                    .. visibles.Where(persona => vigentes[persona.Id].Excede(horario.Id, anio))
                        .Select(persona => new PersonaDto(persona.Id, persona.Nombre)),
                ])),
        ];
    }
}
