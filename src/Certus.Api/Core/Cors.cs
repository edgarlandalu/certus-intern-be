namespace Certus.Api.Core;

public static class Cors
{
    public static void AddCorsDelFrontend(this IServiceCollection servicios, string[] origenes) =>
        servicios.AddCors(opciones => opciones.AddDefaultPolicy(politica => politica
            .WithOrigins(origenes)
            .WithMethods("GET", "POST", "PUT", "PATCH", "DELETE")
            .WithHeaders("Authorization", "Content-Type")
            .WithExposedHeaders("X-Total-Count")));
}
