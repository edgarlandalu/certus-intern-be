using System.Text.Json;
using System.Text.Json.Serialization;
using Certus.Api.Core;
using Certus.Api.Modules.Auditoria.Presentation;
using Certus.Api.Modules.Auth.Presentation;
using Certus.Api.Modules.Calendario.Presentation;
using Certus.Api.Modules.Empleados.Presentation;
using Certus.Api.Modules.Organizacion.Presentation;
using Certus.Api.Modules.Perfiles.Presentation;
using Certus.Api.Modules.Roles.Presentation;
using Certus.Api.Modules.Usuarios.Presentation;
using Certus.Api.Modules.Vacaciones.Presentation;
using Certus.Api.Shared;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);
var configuracion = Configuracion.Leer(builder.Configuration);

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
builder.Services.AddHttpForwarder();
builder.Services.AddDocumentacion();

var app = builder.Build();

app.UseProxiesConfiables(configuracion.ProxiesConfiables);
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

if (configuracion.ModulosActivos.Contains(Configuracion.Organizacion))
{
    app.MapOrganizacion();
}

if (configuracion.ModulosActivos.Contains(Configuracion.Perfiles))
{
    app.MapPerfiles();
}

if (configuracion.ModulosActivos.Contains(Configuracion.Empleados))
{
    app.MapEmpleados();
}

if (configuracion.ModulosActivos.Contains(Configuracion.Usuarios))
{
    app.MapUsuarios();
}

if (configuracion.ModulosActivos.Contains(Configuracion.Roles))
{
    app.MapRoles();
}

if (configuracion.ModulosActivos.Contains(Configuracion.Auth))
{
    app.MapAuth();
}

if (configuracion.ModulosActivos.Contains(Configuracion.Vacaciones))
{
    app.MapVacaciones();
}

app.MapReenvioAFastApi(configuracion.UrlFastApi);

app.Run();
