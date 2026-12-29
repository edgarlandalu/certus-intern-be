namespace Certus.Api.Core;

public sealed record Configuracion(string CadenaConexion, string[] OrigenesCors, string UrlFastApi)
{
    /// <summary>Nada tiene valor por defecto: si falta una variable, la API no arranca.</summary>
    public static Configuracion Leer(IConfiguration valores)
    {
        var origenes = Obligatoria(valores, "CORS_ORIGINS")
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (origenes.Length == 0 || origenes.Contains("*"))
        {
            throw new InvalidOperationException("CORS_ORIGINS necesita al menos un origen y no admite *");
        }

        return new Configuracion(
            Obligatoria(valores, "ConnectionStrings:Certus"), origenes, Obligatoria(valores, "FASTAPI_URL"));
    }

    private static string Obligatoria(IConfiguration valores, string nombre) =>
        valores[nombre] is { Length: > 0 } valor
            ? valor
            : throw new InvalidOperationException($"Falta la variable {nombre.Replace(":", "__")}");
}
