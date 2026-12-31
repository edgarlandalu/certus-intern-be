using Certus.Api.Modules.Auth.Domain;

namespace Certus.Api.Modules.Auth.Application;

public sealed class Salir(ISesiones sesiones)
{
    public Task Ejecutar(string token, CancellationToken cancelacion) =>
        sesiones.Borrar(TokenDeSesion.Hash(token), cancelacion);
}
