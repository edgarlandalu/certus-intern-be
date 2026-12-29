using System.Diagnostics;

namespace Certus.Api.Core;

public static class RegistroDePeticiones
{
    /// <summary>Una línea por petición, sin los parámetros de la URL: pueden llevar datos personales.</summary>
    public static void UseRegistroDePeticiones(this WebApplication app)
    {
        var log = app.Services.GetRequiredService<ILoggerFactory>().CreateLogger("Certus.Peticiones");
        app.Use(async (contexto, siguiente) =>
        {
            var inicio = Stopwatch.GetTimestamp();
            await siguiente(contexto);
            log.LogInformation(
                "{Metodo} {Ruta} {Estatus} {Milisegundos:0} ms",
                contexto.Request.Method,
                contexto.Request.Path,
                contexto.Response.StatusCode,
                Stopwatch.GetElapsedTime(inicio).TotalMilliseconds);
        });
    }
}
