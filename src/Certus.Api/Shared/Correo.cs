using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Certus.Api.Shared;

/// <summary>Las reglas de `email-validator`, la librería con que Python valida los correos.</summary>
// shortcut: no revisa la dirección de escritura en dominios árabes o hebreos; hacerlo si se usan esos dominios.
public static partial class Correo
{
    private const int MaximoBytes = 254;
    private const int MaximoDominio = 253;

    private static readonly string[] DominiosReservados = ["arpa", "invalid", "local", "localhost", "onion", "test"];

    /// <returns>El correo sin espacios alrededor y con el dominio en minúsculas, o null si no es válido.</returns>
    public static string? Normalizar(string texto)
    {
        var partes = texto.Trim().Split('@');
        if (partes is not [var usuario, var dominio]
            || texto.AsSpan().ContainsAny('\r', '\n')
            || !SinCaracteresOcultos(usuario)
            || !SinCaracteresOcultos(dominio)
            || !Usuario().IsMatch(usuario)
            || NormalizarDominio(dominio) is not { } normalizado)
        {
            return null;
        }

        var correo = $"{usuario.Normalize(NormalizationForm.FormC)}@{normalizado}";
        return Encoding.UTF8.GetByteCount(correo) <= MaximoBytes ? correo : null;
    }

    private static string? NormalizarDominio(string dominio)
    {
        var idn = new IdnMapping();
        try
        {
            var ascii = idn.GetAscii(dominio).ToLowerInvariant();
            var etiquetas = ascii.Split('.');
            if (ascii.Length > MaximoDominio
                || etiquetas.Length < 2
                || !etiquetas.All(Etiqueta().IsMatch)
                || !char.IsAsciiLetter(ascii[^1])
                || DominiosReservados.Contains(etiquetas[^1]))
            {
                return null;
            }

            var visible = idn.GetUnicode(ascii);
            return visible.EnumerateRunes().All(EsDeDominio) ? visible : null;
        }
        catch (ArgumentException) // Así informa IdnMapping que el dominio no es válido.
        {
            return null;
        }
    }

    private static bool EsDeDominio(Rune letra) =>
        letra.Value is '.' or '-' || Clase(letra) is 'L' or 'M' or 'N';

    /// <summary>Espacios y caracteres de control harían pasar un correo por otro.</summary>
    private static bool SinCaracteresOcultos(string parte) =>
        parte.EnumerateRunes().Select(Clase).ToArray() is [not 'M', ..] clases && !clases.Any(c => c is 'Z' or 'C');

    /// <summary>Primera letra de la categoría Unicode.</summary>
    private static char Clase(Rune letra) => Rune.GetUnicodeCategory(letra) switch
    {
        <= UnicodeCategory.OtherLetter => 'L',
        <= UnicodeCategory.EnclosingMark => 'M',
        <= UnicodeCategory.OtherNumber => 'N',
        <= UnicodeCategory.ParagraphSeparator => 'Z',
        <= UnicodeCategory.PrivateUse or UnicodeCategory.OtherNotAssigned => 'C',
        _ => 'P', // Puntuación y símbolos.
    };

    [GeneratedRegex(@"^[\w!#$%&'*+\-/=?^`{|}~\u0080-\uFFFF]+(\.[\w!#$%&'*+\-/=?^`{|}~\u0080-\uFFFF]+)*\z")]
    private static partial Regex Usuario();

    // De 1 a 63 caracteres, sin guiones en los extremos; "--" en tercer lugar solo lo usan los dominios xn--.
    [GeneratedRegex(@"^(?!(?!xn)..--)[a-z0-9]([a-z0-9-]{0,61}[a-z0-9])?\z")]
    private static partial Regex Etiqueta();
}
