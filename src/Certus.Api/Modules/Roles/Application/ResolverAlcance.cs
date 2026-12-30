using Certus.Api.Modules.Roles.Domain;

namespace Certus.Api.Modules.Roles.Application;

/// <summary>Lo que roles necesita de organizacion.</summary>
public interface IOrganigrama
{
    Task<IReadOnlyCollection<Guid>> DepartamentosACargo(Guid idEmpleado, CancellationToken cancelacion);

    /// <summary>Solo los que responden directamente, no toda la cadena.</summary>
    Task<IReadOnlyCollection<Guid>> DepartamentosQueRespondenA(
        IReadOnlyCollection<Guid> departamentos, CancellationToken cancelacion);
}

public sealed class ResolverAlcance(IRoles roles, IOrganigrama organigrama)
{
    public async Task<Alcance> Ejecutar(Guid idUsuario, CancellationToken cancelacion)
    {
        var (idEmpleado, rol) = await roles.ExigirRol(idUsuario, cancelacion);
        var departamentos = new HashSet<Guid>();
        if (rol.Base is NombreRol.GERENTE or NombreRol.COORDINADOR or NombreRol.RH)
        {
            departamentos.UnionWith(await organigrama.DepartamentosACargo(idEmpleado, cancelacion));
        }

        if (rol.Base is NombreRol.GERENTE)
        {
            departamentos.UnionWith(await organigrama.DepartamentosQueRespondenA([.. departamentos], cancelacion));
        }

        return new Alcance(rol.Base, idEmpleado, departamentos);
    }
}
