namespace Certus.Api.Core;

public sealed record RespuestaError(string Detail);

public static class Errores
{
    /// <summary>El log guarda la excepción; el cliente no debe ver detalles internos.</summary>
    public static void UseErroresEnJson(this WebApplication app) =>
        app.UseExceptionHandler(manejador => manejador.Run(contexto =>
            contexto.Response.WriteAsJsonAsync(new RespuestaError("Error interno del servidor"))));
}
