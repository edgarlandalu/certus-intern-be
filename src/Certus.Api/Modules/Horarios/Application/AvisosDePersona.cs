using Certus.Api.Modules.Horarios.Domain;
using Certus.Api.Shared;

namespace Certus.Api.Modules.Horarios.Application;

/// <summary>Lo que la ley permite con condiciones en los días que se acaban de asignar.</summary>
public sealed class AvisosDePersona(IDescansosOficiales descansos, TimeProvider reloj)
{
    private const int MaximoDias = 31; // Una fija no tiene final, y sus semanas se repiten.

    public async Task<IReadOnlyDictionary<Guid, IReadOnlyList<string>>> De(
        IReadOnlyDictionary<Guid, HorarioVigente> vigentes, DateOnly desde, DateOnly? hasta, CancellationToken cancelacion)
    {
        var primero = desde > reloj.Hoy() ? desde : reloj.Hoy();
        var limite = primero.AddDays(MaximoDias - 1);
        var ultimo = hasta < limite ? hasta.Value : limite;
        if (ultimo < primero)
        {
            return vigentes.ToDictionary(par => par.Key, IReadOnlyList<string> (_) => []);
        }

        var oficiales = await descansos.Entre(primero, ultimo, cancelacion);
        return vigentes.ToDictionary(
            par => par.Key,
            IReadOnlyList<string> (par) =>
                [.. LimitesDeJornada.Avisos(par.Value.Entre(primero, ultimo), oficiales).Select(TextoDeAviso.De).Distinct()]);
    }
}
