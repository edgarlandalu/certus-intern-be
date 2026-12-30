using System.Net;

namespace Certus.Api.Core;

/// <param name="ProxiesConfiables">Redes cuyo X-Forwarded-For se acepta; vacía, no se acepta de nadie.</param>
public sealed record Configuracion(
    string CadenaConexion,
    string[] OrigenesCors,
    string UrlFastApi,
    string[] ModulosActivos,
    IPNetwork[] ProxiesConfiables)
{
    public const string Calendario = "calendario";

    public const string Organizacion = "organizacion";
    public const string Perfiles = "perfiles";
    public const string Empleados = "empleados";
    public const string Usuarios = "usuarios";
    public const string Roles = "roles";
    public const string Auth = "auth";
    public const string Vacaciones = "vacaciones";

    private static readonly string[] Modulos =
        [Calendario, Organizacion, Perfiles, Empleados, Usuarios, Roles, Auth, Vacaciones];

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
            activos,
            [.. Lista(valores["PROXIES_CONFIABLES"] ?? "").Select(Red)]);
    }

    /// <summary>Una red /0 confiaría en cualquiera y permitiría falsificar la IP de la auditoría.</summary>
    private static IPNetwork Red(string valor) =>
        IPNetwork.TryParse(valor, out var red) && red.PrefixLength > 0
            ? red
            : throw new InvalidOperationException(
                $"PROXIES_CONFIABLES necesita redes como 172.18.0.5/32, no {valor}");

    private static string[] Lista(string valor) =>
        valor.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    private static string Obligatoria(IConfiguration valores, string nombre) =>
        valores[nombre] is { Length: > 0 } valor
            ? valor
            : throw new InvalidOperationException($"Falta la variable {nombre.Replace(":", "__")}");
}
