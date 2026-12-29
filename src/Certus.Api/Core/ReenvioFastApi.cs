using Yarp.ReverseProxy.Transforms;

namespace Certus.Api.Core;

public static class ReenvioFastApi
{
    /// <summary>FastAPI atiende toda ruta que C# no tenga, y valida él mismo la sesión.</summary>
    public static void MapReenvioAFastApi(this WebApplication app, string urlFastApi) =>
        app.MapForwarder("/{**ruta}", urlFastApi, transformaciones =>
        {
            // Sin el host original, las redirecciones de FastAPI apuntarían a su dirección interna.
            transformaciones.AddOriginalHost();
            // Sin Origin, FastAPI no agrega cabeceras CORS: ya las pone C#.
            transformaciones.AddRequestHeaderRemove("Origin");
            // Reemplaza lo que envíe el cliente, para que no pueda falsificar su IP en la auditoría.
            transformaciones.AddXForwarded(ForwardedTransformActions.Set);
        }).AllowAnonymous();
}
