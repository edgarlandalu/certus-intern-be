using Certus.Api.Modules.Roles.Application;
using Certus.Api.Modules.Usuarios.Application;

namespace Certus.Api.Modules.Usuarios.Infrastructure;

public sealed class ProteccionDeRh(ProtegerUltimoRh protegerUltimoRh) : IProteccionDeRh
{
    public Task ExigirOtraPersonaDeRh(Guid idEmpleado, CancellationToken cancelacion) =>
        protegerUltimoRh.Ejecutar(idEmpleado, cancelacion);
}
