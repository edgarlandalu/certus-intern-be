using System.Text.Json;
using System.Text.Json.Serialization;
using Certus.Api.Core;
using Certus.Api.Modules.Auth.Presentation;
using Certus.Api.Modules.Calendario.Presentation;
using Certus.Api.Modules.Roles.Presentation;
using Certus.Api.Shared;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);
var configuracion = Configuracion.Leer(builder.Configuration);

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddDbContext<CertusDbContext>(opciones => opciones.UseSqlServer(configuracion.CadenaConexion));
builder.Services.ConfigureHttpJsonOptions(opciones =>
{
    opciones.SerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower;
    opciones.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
});
builder.Services.AddExceptionHandler<ManejadorDeExcepciones>();
builder.Services.AddCorsDelFrontend(configuracion.OrigenesCors);
builder.Services.AddSesionObligatoria();
builder.Services.AddPermisos();
builder.Services.AddCalendario();
builder.Services.AddHttpForwarder();
builder.Services.AddDocumentacion();

var app = builder.Build();

app.UseRegistroDePeticiones();
app.UseErroresEnJson();
if (app.Environment.IsDevelopment())
{
    app.UseDocumentacion();
}

// Después de Swagger UI: si no, el reenvío a FastAPI capturaría sus archivos.
app.UseRouting();
app.UseCors();
app.UseAuthentication();
app.UseAuthorization();
app.MapSalud();

// Un módulo inactivo no registra sus rutas, así que las atiende FastAPI.
if (configuracion.ModulosActivos.Contains(Configuracion.Calendario))
{
    app.MapCalendario();
}

app.MapReenvioAFastApi(configuracion.UrlFastApi);

app.Run();
