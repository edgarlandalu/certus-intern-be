using System.Net.Http.Headers;
using System.Net.Http.Json;
using Xunit;

namespace Certus.Tests.Contrato;

/// <summary>
/// Backends contra los que corren las pruebas de contrato. Escriben datos: CONTRATO_URLS solo debe apuntar a una base
/// desechable. Sin ella se omiten; `docker compose run --rm contrato` prepara todo.
/// </summary>
public static class Backend
{
    /// <summary>Las clases comparten cuentas y registros, así que corren una después de otra.</summary>
    public const string Coleccion = "Contrato";

    private static readonly Dictionary<(string Url, string Cuenta), string> Tokens = [];

    private static string[] Urls =>
        (Environment.GetEnvironmentVariable("CONTRATO_URLS") ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries);

    public static TheoryData<string> Todos => new(Urls);

    /// <summary>El otro backend, para peticiones simultáneas entre ambos; si solo hay uno, el mismo.</summary>
    public static string Otro(string url) => Urls.FirstOrDefault(otra => otra != url, url);

    private static CancellationToken Cancelacion => TestContext.Current.CancellationToken;

    /// <summary>Para lo que C# garantiza y Python no.</summary>
    public static async Task<bool> EsCSharp(string url)
    {
        using var cliente = Anonimo(url);
        return (await cliente.Enviar("GET", "health")).Headers.Server.ToString() == "Kestrel";
    }

    public static HttpClient Anonimo(string url) => new() { BaseAddress = new Uri($"{url}/api/v1/") };

    /// <param name="cuenta">Una de las que crea scripts/seed_vacaciones.py, sin el dominio.</param>
    public static async Task<HttpClient> Como(string url, string cuenta)
    {
        if (!Tokens.TryGetValue((url, cuenta), out var token))
        {
            token = await IniciarSesion(url, cuenta);
            Tokens[(url, cuenta)] = token;
        }

        return ConToken(url, token);
    }

    public static HttpClient ConToken(string url, string token)
    {
        var cliente = Anonimo(url);
        cliente.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return cliente;
    }

    public static async Task<string> IniciarSesion(string url, string cuenta)
    {
        using var cliente = Anonimo(url);
        var datos = new { email = $"{cuenta}@prueba.certus.mx", password = "Prueba1234" };
        var sesion = await cliente.PostAsJsonAsync("auth/login", datos, Cancelacion).Espera(200);
        return sesion.GetProperty("token").GetString()!;
    }

    public static async Task<HttpResponseMessage> Enviar(
        this HttpClient cliente, string metodo, string ruta, string? cuerpo = null) =>
        await cliente.SendAsync(
            new HttpRequestMessage(new HttpMethod(metodo), ruta)
            {
                Content = cuerpo is null ? null : new StringContent(cuerpo, null, "application/json"),
            },
            Cancelacion);

    public static async Task<Guid> IdEmpleado(HttpClient cliente) =>
        (await cliente.Enviar("GET", "roles/me").Espera(200)).Id("id_empleado");
}
