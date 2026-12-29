using Microsoft.AspNetCore.HttpOverrides;
using IPNetwork = System.Net.IPNetwork;

namespace Certus.Api.Core;

public static class ProxiesConfiables
{
    /// <summary>Toma la IP y el protocolo del usuario de las cabeceras del proxy, solo si la petición viene de él.</summary>
    public static void UseProxiesConfiables(this WebApplication app, IPNetwork[] redes)
    {
        // Sin redes, el middleware aceptaría la cabecera de cualquiera.
        if (redes.Length == 0)
        {
            return;
        }

        var opciones = new ForwardedHeadersOptions
        {
            ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto,
        };
        opciones.KnownProxies.Clear();
        opciones.KnownIPNetworks.Clear();
        foreach (var red in redes)
        {
            opciones.KnownIPNetworks.Add(red);
        }

        app.UseForwardedHeaders(opciones);
    }
}
