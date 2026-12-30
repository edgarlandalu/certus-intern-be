using System.Net;
using System.Net.Http.Json;
using Certus.Api.Core;
using Certus.Api.Shared;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Certus.Tests;

public sealed class BaseDeLaApiTests : IAsyncDisposable
{
    private const string Frontend = "http://frontend.test";

    private readonly WebApplicationFactory<Program> _api = new WebApplicationFactory<Program>()
        .WithWebHostBuilder(host => host
            .UseSetting("ConnectionStrings:Certus", "Server=127.0.0.1,1;Connect Timeout=1;Encrypt=false")
            .UseSetting("CORS_ORIGINS", Frontend));

    public ValueTask DisposeAsync() => _api.DisposeAsync();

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

    /// <summary>Sin sesión: no responde 401, que cerraría la del frontend.</summary>
    [Theory]
    [InlineData("GET", "/api/v1/no-existe", 404, "Not Found")]
    [InlineData("POST", "/api/v1/auth/login/token", 404, "Not Found")]
    [InlineData("DELETE", "/api/v1/vacaciones/saldo", 405, "Method Not Allowed")]
    public async Task Una_ruta_o_un_metodo_inexistente_responde_en_JSON(
        string metodo, string ruta, int estatus, string detalle)
    {
        var peticion = new HttpRequestMessage(new HttpMethod(metodo), ruta);
        peticion.Headers.Add("Origin", Frontend);

        var respuesta = await _api.CreateClient().SendAsync(peticion, Cancelacion);

        Assert.Equal(estatus, (int)respuesta.StatusCode);
        Assert.Equal(detalle, await LeerDetalle(respuesta));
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
    [InlineData("CORS_ORIGINS", "")]
    [InlineData("CORS_ORIGINS", "*")]
    public void Una_configuracion_insegura_impide_arrancar(string nombre, string valor)
    {
        var valores = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:Certus"] = "Server=x",
            ["CORS_ORIGINS"] = Frontend,
            [nombre] = valor,
        }).Build();

        Assert.Throws<InvalidOperationException>(() => Configuracion.Leer(valores));
    }

    private static CancellationToken Cancelacion => TestContext.Current.CancellationToken;

    private static async Task<string?> LeerDetalle(HttpResponseMessage respuesta) =>
        (await respuesta.Content.ReadFromJsonAsync<Dictionary<string, string>>(Cancelacion))?["detail"];
}
