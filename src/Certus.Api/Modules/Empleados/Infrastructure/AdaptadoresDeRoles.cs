using Certus.Api.Modules.Empleados.Application;
using Certus.Api.Modules.Empleados.Domain;
using Certus.Api.Modules.Roles.Application;
using Certus.Api.Modules.Roles.Domain;

namespace Certus.Api.Modules.Empleados.Infrastructure;

public sealed class Alcances(ResolverAlcance resolverAlcance) : IAlcances
{
    public async Task<AlcanceEmpleados> DeUsuario(Guid idUsuario, CancellationToken cancelacion)
    {
        var alcance = await resolverAlcance.Ejecutar(idUsuario, cancelacion);
        return new AlcanceEmpleados(alcance.Rol.Base == NombreRol.RH, alcance.IdEmpleado, alcance.DepartamentosACargo);
    }
}

public sealed class ProteccionDeRh(ProtegerUltimoRh protegerUltimoRh) : IProteccionDeRh
{
    public Task ExigirOtraPersonaDeRh(Guid idEmpleado, CancellationToken cancelacion) =>
        protegerUltimoRh.Ejecutar(idEmpleado, cancelacion);
}
