using System.Text.Json;
using Xunit;

namespace Certus.Tests.Contrato;

/// <summary>Comprobaciones que comparten las pruebas de contrato.</summary>
public static class Respuestas
{
    public static async Task<JsonElement> Espera(this Task<HttpResponseMessage> peticion, int estatus)
    {
        var respuesta = await peticion;
        var texto = await respuesta.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        var solicitud = respuesta.RequestMessage!;
        Assert.True(
            estatus == (int)respuesta.StatusCode,
            $"{solicitud.Method} {solicitud.RequestUri}: {(int)respuesta.StatusCode} en vez de {estatus}. {texto}");
        return texto.Length == 0 ? default : JsonDocument.Parse(texto).RootElement;
    }

    public static async Task Rechaza(this Task<HttpResponseMessage> peticion, int estatus, params string[] errores) =>
        Assert.Equal(errores, Errores(await peticion.Espera(estatus)));

    public static void Igual(object esperado, JsonElement recibido) =>
        Assert.True(
            JsonElement.DeepEquals(JsonSerializer.SerializeToElement(esperado), recibido),
            $"Esperado: {JsonSerializer.Serialize(esperado)}\nRecibido: {recibido}");

    public static string[] Campos(JsonElement cuerpo) =>
        [.. cuerpo.GetProperty("detail").EnumerateArray().Select(Loc)];

    public static Guid Id(this JsonElement registro, string campo = "id") => registro.GetProperty(campo).GetGuid();

    /// <summary>`detail` es un texto o una lista con `loc` y `msg`.</summary>
    private static string[] Errores(JsonElement cuerpo)
    {
        var detalle = cuerpo.GetProperty("detail");
        return detalle.ValueKind == JsonValueKind.String
            ? [detalle.GetString()!]
            : [.. detalle.EnumerateArray().Select(e => $"{Loc(e)}: {e.GetProperty("msg").GetString()}")];
    }

    private static string Loc(JsonElement error) => string.Join('.', error.GetProperty("loc").EnumerateArray());
}
