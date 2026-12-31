using Certus.Api.Modules.Vacaciones.Domain;

namespace Certus.Api.Modules.Vacaciones.Application;

public sealed record EstimadoDto(int Dias);

/// <summary>Los días que consume un periodo. Es el mismo conteo para estimarlos y para solicitarlos.</summary>
public sealed class ContarDias(IDescansos descansos, IHorariosDePersonas horarios)
{
    /// <returns>0 si la persona no trabaja ninguno de esos días.</returns>
    public async Task<int> Ejecutar(Guid idEmpleado, PeriodoSolicitado periodo, CancellationToken cancelacion)
    {
        periodo.ExigirRango();
        return periodo.ContarLaborables(
            await descansos.Entre(periodo.Inicio, periodo.Fin, cancelacion),
            await horarios.Trabaja(idEmpleado, periodo.Inicio, periodo.Fin, cancelacion));
    }
}
