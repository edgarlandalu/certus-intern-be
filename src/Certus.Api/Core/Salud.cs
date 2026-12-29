using Certus.Api.Shared;

namespace Certus.Api.Core;

public sealed record EstadoSalud(string Status);

public static class Salud
{
    public static void MapSalud(this WebApplication app)
    {
        var salud = app.MapGroup("/api/v1/health").WithTags("health").AllowAnonymous();

        salud.MapGet("/", () => new EstadoSalud("ok"))
            .WithSummary("La API responde");

        salud.MapGet("/ready", async (CertusDbContext db, CancellationToken cancelacion) =>
                await db.Database.CanConnectAsync(cancelacion)
                    ? Results.Ok(new EstadoSalud("ok"))
                    : Results.Json(
                        new RespuestaError("Sin conexión con la base de datos"),
                        statusCode: StatusCodes.Status503ServiceUnavailable))
            .WithSummary("La API responde y llega a la base de datos")
            .Produces<EstadoSalud>()
            .Produces<RespuestaError>(StatusCodes.Status503ServiceUnavailable);
    }
}
