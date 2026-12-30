using Certus.Api.Modules.Roles.Domain;

namespace Certus.Api.Modules.Roles.Application;

public interface IPersonasDeRh
{
    /// <summary>
    /// Empleados con rol base RH que pueden entrar. Dentro de una transacción, nadie más los cambia hasta que termine.
    /// </summary>
    Task<IReadOnlyCollection<Guid>> ConAccesoBloqueadas(CancellationToken cancelacion);
}

/// <summary>El sistema no se queda sin una persona de RH que pueda entrar.</summary>
public sealed class ProtegerUltimoRh(IPersonasDeRh personas)
{
    /// <summary>Se llama en la misma transacción que le quita el acceso al empleado.</summary>
    public async Task Ejecutar(Guid idEmpleado, CancellationToken cancelacion)
    {
        var conAcceso = await personas.ConAccesoBloqueadas(cancelacion);
        if (conAcceso.Count == 1 && conAcceso.Contains(idEmpleado))
        {
            throw new UltimoRhException();
        }
    }
}
