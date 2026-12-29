namespace Certus.Api.Core;

public sealed record Configuracion(
    string CadenaConexion, string[] OrigenesCors, string UrlFastApi, string[] ModulosActivos)
{
    public const string Calendario = "calendario";

    private static readonly string[] Modulos = [Calendario];

    /// <summary>Si falta una variable obligatoria o es insegura, la API no arranca.</summary>
    public static Configuracion Leer(IConfiguration valores)
    {
        var origenes = Lista(Obligatoria(valores, "CORS_ORIGINS"));
        if (origenes.Length == 0 || origenes.Contains("*"))
        {
            throw new InvalidOperationException("CORS_ORIGINS necesita al menos un origen y no admite *");
        }

        // Vacía es válida: FastAPI atiende todos los módulos.
        var activos = Lista(valores["MODULOS_ACTIVOS"] ?? "");
        if (activos.Except(Modulos).FirstOrDefault() is { } desconocido)
        {
            throw new InvalidOperationException($"MODULOS_ACTIVOS tiene un módulo desconocido: {desconocido}");
        }

        return new Configuracion(
            Obligatoria(valores, "ConnectionStrings:Certus"),
            origenes,
            Obligatoria(valores, "FASTAPI_URL"),
            activos);
    }

    private static string[] Lista(string valor) =>
        valor.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    private static string Obligatoria(IConfiguration valores, string nombre) =>
        valores[nombre] is { Length: > 0 } valor
            ? valor
            : throw new InvalidOperationException($"Falta la variable {nombre.Replace(":", "__")}");
}
