using System.Text.Json;
using System.Text.Json.Serialization;
using Certus.Api.Comandos;
using Certus.Api.Core;
using Certus.Api.Modules.Auditoria.Presentation;
using Certus.Api.Modules.Auth.Presentation;
using Certus.Api.Modules.Calendario.Presentation;
using Certus.Api.Modules.Empleados.Presentation;
using Certus.Api.Modules.Horarios.Presentation;
using Certus.Api.Modules.Organizacion.Presentation;
using Certus.Api.Modules.Perfiles.Presentation;
using Certus.Api.Modules.Roles.Presentation;
using Certus.Api.Modules.Usuarios.Presentation;
using Certus.Api.Modules.Vacaciones.Presentation;
using Certus.Api.Shared;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);
var configuracion = Configuracion.Leer(builder.Configuration);

// El mismo límite que el proxy: el cuerpo se lee completo en memoria, también antes de iniciar sesión.
builder.WebHost.ConfigureKestrel(opciones => opciones.Limits.MaxRequestBodySize = Entrada.MaximoBytesDelCuerpo);

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddDbContext<CertusDbContext>(opciones => opciones.UseSqlServer(configuracion.CadenaConexion));
builder.Services.AddScoped<ITransacciones, Transacciones>();
builder.Services.ConfigureHttpJsonOptions(opciones =>
{
    opciones.SerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower;
    opciones.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
});
builder.Services.AddExceptionHandler<ManejadorDeExcepciones>();
builder.Services.AddCorsDelFrontend(configuracion.OrigenesCors);
builder.Services.AddSesionObligatoria();
builder.Services.AddPermisos();
builder.Services.AddAuditoria();
builder.Services.AddCalendario();
builder.Services.AddOrganizacion();
builder.Services.AddPerfiles();
builder.Services.AddEmpleados();
builder.Services.AddUsuarios();
builder.Services.AddRoles();
builder.Services.AddAuth();
builder.Services.AddVacaciones();
builder.Services.AddHorarios();
builder.Services.AddDocumentacion();
builder.Services.AddComandos();

var app = builder.Build();

if (await app.EjecutarComando(args) is { } codigoDeSalida)
{
    return codigoDeSalida;
}

app.UseProxiesConfiables(configuracion.ProxiesConfiables);
app.UseRegistroDePeticiones();
app.UseErroresEnJson();
if (app.Environment.IsDevelopment())
{
    app.UseDocumentacion();
}

// Después de Swagger UI: si no, sus archivos responderían 404.
app.UseRouting();
app.UseCors();
app.UseRutasInexistentes();
app.UseAuthentication();
app.UseAuthorization();
app.MapSalud();

app.MapCalendario();
app.MapOrganizacion();
app.MapPerfiles();
app.MapEmpleados();
app.MapUsuarios();
app.MapRoles();
app.MapAuth();
app.MapVacaciones();
app.MapHorarios();

app.Run();
return 0;
