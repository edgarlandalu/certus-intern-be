using Certus.Api.Core;
using Certus.Api.Shared;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);
var configuracion = Configuracion.Leer(builder.Configuration);

builder.Services.AddDbContext<CertusDbContext>(opciones => opciones.UseSqlServer(configuracion.CadenaConexion));
builder.Services.AddCorsDelFrontend(configuracion.OrigenesCors);
builder.Services.AddHttpForwarder();
builder.Services.AddOpenApi();

var app = builder.Build();

app.UseErroresEnJson();
if (app.Environment.IsDevelopment())
{
    app.UseDocumentacion();
}

// Después de Swagger UI: si no, el reenvío a FastAPI capturaría sus archivos.
app.UseRouting();
app.UseCors();
app.MapSalud();
app.MapReenvioAFastApi(configuracion.UrlFastApi);

app.Run();
