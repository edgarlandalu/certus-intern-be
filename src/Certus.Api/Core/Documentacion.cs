using Microsoft.OpenApi;

namespace Certus.Api.Core;

public static class Documentacion
{
    private const string Esquema = "Bearer";

    public static void AddDocumentacion(this IServiceCollection servicios) =>
        servicios.AddOpenApi(opciones => opciones.AddDocumentTransformer((documento, _, _) =>
        {
            documento.Components ??= new OpenApiComponents();
            documento.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
            documento.Components.SecuritySchemes[Esquema] = new OpenApiSecurityScheme
            {
                Type = SecuritySchemeType.Http,
                Scheme = "bearer",
                Description = "Token que devuelve POST /api/v1/auth/login",
            };
            documento.Security =
                [new OpenApiSecurityRequirement { [new OpenApiSecuritySchemeReference(Esquema, documento)] = [] }];
            return Task.CompletedTask;
        }));

    /// <summary>Swagger UI en /docs, con lo que atiende C# y lo que todavía atiende FastAPI.</summary>
    public static void UseDocumentacion(this WebApplication app)
    {
        app.MapOpenApi().AllowAnonymous();
        app.UseSwaggerUI(opciones =>
        {
            opciones.RoutePrefix = "docs";
            opciones.DocumentTitle = "Certus API";
            opciones.SwaggerEndpoint("/openapi/v1.json", "C#");
            opciones.SwaggerEndpoint("/openapi.json", "FastAPI");
        });
    }

    /// <summary>Grupo de rutas con su etiqueta y los errores que puede dar cualquiera de ellas.</summary>
    public static RouteGroupBuilder MapRecurso(this WebApplication app, string ruta, string etiqueta) =>
        app.MapGroup(ruta)
            .WithTags(etiqueta)
            .WithMetadata(
                new ProducesResponseTypeMetadata(401, typeof(RespuestaError), ["application/json"]),
                new ProducesResponseTypeMetadata(422, typeof(RespuestaEntradaInvalida), ["application/json"]));

    public static RouteHandlerBuilder ProducesErrores(this RouteHandlerBuilder endpoint, params int[] estatus)
    {
        foreach (var codigo in estatus)
        {
            endpoint.Produces<RespuestaError>(codigo);
        }

        return endpoint;
    }

    /// <summary>
    /// Documenta el cuerpo de un endpoint que lo lee con Entrada. No usa Accepts porque ese método también filtra
    /// rutas: una petición con otro Content-Type terminaría en FastAPI.
    /// </summary>
    public static RouteHandlerBuilder DocumentaCuerpo<T>(this RouteHandlerBuilder endpoint) =>
        endpoint.AddOpenApiOperationTransformer(async (operacion, contexto, cancelacion) =>
            operacion.RequestBody = new OpenApiRequestBody
            {
                Required = true,
                Content = new Dictionary<string, OpenApiMediaType>
                {
                    ["application/json"] = new()
                    {
                        Schema = await contexto.GetOrCreateSchemaAsync(typeof(T), cancellationToken: cancelacion),
                    },
                },
            });
}
