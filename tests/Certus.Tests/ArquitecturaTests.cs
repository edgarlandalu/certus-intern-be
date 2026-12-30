using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Certus.Api.Shared;
using Xunit;

namespace Certus.Tests;

/// <summary>
/// Domain y Application no dependen de otras capas, de otros módulos ni de un framework. Todo vive en un proyecto, así
/// que el compilador no lo vigila.
/// </summary>
public sealed partial class ArquitecturaTests
{
    private const BindingFlags Todos = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance
        | BindingFlags.Static | BindingFlags.DeclaredOnly;

    [Fact]
    public void Domain_y_Application_solo_nombran_lo_permitido()
    {
        var modulos = Path.Combine(Raiz(), "src", "Certus.Api", "Modules");
        var archivos = Directory.GetFiles(modulos, "*.cs", SearchOption.AllDirectories)
            .Select(ruta => (Ruta: Path.GetRelativePath(modulos, ruta), Partes: Path.GetRelativePath(modulos, ruta).Split(Path.DirectorySeparatorChar)))
            .Where(archivo => archivo.Partes[1] is "Domain" or "Application")
            .ToArray();
        Assert.NotEmpty(archivos);

        Assert.Empty(
            from archivo in archivos
            from Match nombre in Dependencia().Matches(File.ReadAllText(Path.Combine(modulos, archivo.Ruta)))
            where !Permitido(nombre.Value, archivo.Partes[0], archivo.Partes[1])
            select $"{archivo.Ruta}: {nombre.Value}");
    }

    /// <summary>ASP.NET Core y lo de Shared que usa EF están disponibles sin un using que los delate.</summary>
    [Fact]
    public void Domain_y_Application_no_usan_tipos_de_un_framework()
    {
        var tipos = typeof(CertusDbContext).Assembly.GetTypes()
            .Where(tipo => tipo.Namespace is { } nombre && Capa().IsMatch(nombre))
            .ToArray();
        Assert.NotEmpty(tipos);

        Assert.Empty(
            from tipo in tipos
            from usado in Usados(tipo).SelectMany(Desglosar)
            where usado.Namespace?.StartsWith("Microsoft.", StringComparison.Ordinal) == true
                || typeof(CertusDbContext).IsAssignableFrom(usado)
            select $"{tipo.FullName}: {usado.FullName}");
    }

    private static bool Permitido(string nombre, string modulo, string capa) =>
        nombre == $"Certus.Api.Modules.{modulo}.Domain" || nombre == $"Certus.Api.Modules.{modulo}.{capa}";

    private static IEnumerable<Type> Usados(Type tipo) =>
    [
        .. tipo.GetInterfaces(),
        .. tipo.BaseType is { } padre ? [padre] : Type.EmptyTypes,
        .. tipo.GetFields(Todos).Select(campo => campo.FieldType),
        .. tipo.GetConstructors(Todos).SelectMany(Parametros),
        .. tipo.GetMethods(Todos).SelectMany(metodo => Parametros(metodo).Append(metodo.ReturnType)),
    ];

    private static IEnumerable<Type> Parametros(MethodBase metodo) =>
        metodo.GetParameters().Select(parametro => parametro.ParameterType)
            .Concat(metodo.GetMethodBody()?.LocalVariables.Select(variable => variable.LocalType) ?? []);

    /// <summary>El tipo y los que lleva dentro, como en <c>Task&lt;T&gt;</c>.</summary>
    private static IEnumerable<Type> Desglosar(Type tipo) =>
        (tipo.HasElementType ? [tipo.GetElementType()!] : tipo.GetGenericArguments()).SelectMany(Desglosar).Prepend(tipo);

    private static string Raiz([CallerFilePath] string archivo = "") =>
        Path.GetFullPath(Path.Combine(Path.GetDirectoryName(archivo)!, "..", ".."));

    [GeneratedRegex(@"\bMicrosoft\.\w+|\bCertus\.Api\.(Core|Modules\.\w+\.\w+)")]
    private static partial Regex Dependencia();

    [GeneratedRegex(@"^Certus\.Api\.Modules\.\w+\.(Domain|Application)$")]
    private static partial Regex Capa();
}
