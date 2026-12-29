namespace Certus.Api.Core;

public static class Documentacion
{
    /// <summary>Swagger UI en /docs, con lo que atiende C# y lo que todavía atiende FastAPI.</summary>
    public static void UseDocumentacion(this WebApplication app)
    {
        app.MapOpenApi();
        app.UseSwaggerUI(opciones =>
        {
            opciones.RoutePrefix = "docs";
            opciones.DocumentTitle = "Certus API";
            opciones.SwaggerEndpoint("/openapi/v1.json", "C#");
            opciones.SwaggerEndpoint("/openapi.json", "FastAPI");
        });
    }
}
