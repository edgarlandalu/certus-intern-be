namespace Certus.Api.Core;

public static class Cors
{
    /// <summary>Cabecera con cuántos registros hay en todas las páginas.</summary>
    public const string Total = "X-Total-Count";

    public static void AddCorsDelFrontend(this IServiceCollection servicios, string[] origenes) =>
        servicios.AddCors(opciones => opciones.AddDefaultPolicy(politica => politica
            .WithOrigins(origenes)
            .WithMethods("GET", "POST", "PUT", "PATCH", "DELETE")
            .WithHeaders("Authorization", "Content-Type")
            .WithExposedHeaders(Total)));
}
