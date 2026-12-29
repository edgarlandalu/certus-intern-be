using System.Net;
using System.Net.Http.Json;
using Certus.Api.Core;
using Certus.Api.Shared;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Certus.Tests;

public sealed class BaseDeLaApiTests : IAsyncLifetime
{
    private const string Frontend = "http://frontend.test";

    private readonly WebApplication _fastApi = CrearFastApiFalso();
    private WebApplicationFactory<Program> _api = null!;

    public async ValueTask InitializeAsync()
    {
        await _fastApi.StartAsync();
        _api = new WebApplicationFactory<Program>().WithWebHostBuilder(host => host
            .UseSetting("ConnectionStrings:Certus", "Server=127.0.0.1,1;Connect Timeout=1;Encrypt=false")
            .UseSetting("CORS_ORIGINS", Frontend)
            .UseSetting("FASTAPI_URL", _fastApi.Urls.Single()));
    }

    public async ValueTask DisposeAsync()
    {
        await _api.DisposeAsync();
        await _fastApi.DisposeAsync();
    }

    [Theory]
    [InlineData("/api/v1/health")]
    [InlineData("/api/v1/health/")]
    public async Task Salud_la_responde_CSharp(string ruta)
    {
        var respuesta = await _api.CreateClient().GetAsync(ruta, Cancelacion);

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        Assert.Equal("""{"status":"ok"}""", await respuesta.Content.ReadAsStringAsync(Cancelacion));
    }

    [Fact]
    public async Task Sin_base_de_datos_ready_responde_503()
    {
        var respuesta = await _api.CreateClient().GetAsync("/api/v1/health/ready", Cancelacion);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, respuesta.StatusCode);
        Assert.Equal("Sin conexión con la base de datos", await LeerDetalle(respuesta));
    }

    [Fact]
    public async Task Un_error_no_previsto_responde_500_sin_detalles()
    {
        var api = _api.WithWebHostBuilder(host => host.ConfigureTestServices(servicios =>
            servicios.AddScoped<CertusDbContext>(_ => throw new InvalidOperationException("secreto"))));

        var respuesta = await api.CreateClient().GetAsync("/api/v1/health/ready", Cancelacion);

        Assert.Equal(HttpStatusCode.InternalServerError, respuesta.StatusCode);
        Assert.Equal("Error interno del servidor", await LeerDetalle(respuesta));
    }

    [Fact]
    public async Task Lo_que_CSharp_no_tiene_se_reenvia_sin_Origin_ni_IP_falsa()
    {
        var peticion = new HttpRequestMessage(HttpMethod.Patch, "/api/v1/empleados/1?limit=5");
        peticion.Headers.Add("Origin", Frontend);
        peticion.Headers.Add("X-Forwarded-For", "6.6.6.6");
        peticion.Headers.Add("Authorization", "Bearer abc");

        var respuesta = await _api.CreateClient().SendAsync(peticion, Cancelacion);
        var recibida = await respuesta.Content.ReadFromJsonAsync<PeticionRecibida>(Cancelacion);

        Assert.Equal(new PeticionRecibida("PATCH", "/api/v1/empleados/1?limit=5", "localhost", "Bearer abc", "", ""), recibida);
        Assert.Equal([Frontend], respuesta.Headers.GetValues("Access-Control-Allow-Origin"));
        Assert.Equal(["X-Total-Count"], respuesta.Headers.GetValues("Access-Control-Expose-Headers"));
    }

    [Theory]
    [InlineData(Frontend, true)]
    [InlineData("http://ajeno.test", false)]
    public async Task CORS_solo_acepta_al_frontend(string origen, bool permitido)
    {
        var peticion = new HttpRequestMessage(HttpMethod.Options, "/api/v1/empleados/");
        peticion.Headers.Add("Origin", origen);
        peticion.Headers.Add("Access-Control-Request-Method", "PATCH");

        var respuesta = await _api.CreateClient().SendAsync(peticion, Cancelacion);

        Assert.Equal(permitido, respuesta.Headers.Contains("Access-Control-Allow-Origin"));
    }

    [Theory]
    [InlineData("ConnectionStrings:Certus", "")]
    [InlineData("FASTAPI_URL", "")]
    [InlineData("CORS_ORIGINS", "")]
    [InlineData("CORS_ORIGINS", "*")]
    [InlineData("MODULOS_ACTIVOS", "inexistente")]
    public void Una_configuracion_insegura_impide_arrancar(string nombre, string valor)
    {
        var valores = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:Certus"] = "Server=x",
            ["FASTAPI_URL"] = "http://x",
            ["CORS_ORIGINS"] = Frontend,
            [nombre] = valor,
        }).Build();

        Assert.Throws<InvalidOperationException>(() => Configuracion.Leer(valores));
    }

    private static CancellationToken Cancelacion => TestContext.Current.CancellationToken;

    private static async Task<string?> LeerDetalle(HttpResponseMessage respuesta) =>
        (await respuesta.Content.ReadFromJsonAsync<Dictionary<string, string>>(Cancelacion))?["detail"];

    private static WebApplication CrearFastApiFalso()
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        var app = builder.Build();
        app.Map("/{**ruta}", (HttpRequest peticion) => new PeticionRecibida(
            peticion.Method,
            peticion.Path + peticion.QueryString,
            peticion.Host.Value ?? "",
            peticion.Headers.Authorization.ToString(),
            peticion.Headers.Origin.ToString(),
            peticion.Headers["X-Forwarded-For"].ToString()));
        return app;
    }

    private sealed record PeticionRecibida(
        string Metodo, string Ruta, string Host, string Autorizacion, string Origen, string IpReenviada);
}
