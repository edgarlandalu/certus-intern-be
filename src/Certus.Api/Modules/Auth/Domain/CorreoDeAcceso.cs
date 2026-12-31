using System.Text.RegularExpressions;

namespace Certus.Api.Modules.Auth.Domain;

/// <summary>El correo con el que se entra, que puede venir del expediente sin validar.</summary>
public static partial class CorreoDeAcceso
{
    public static string Normalizar(string correo)
    {
        var normalizado = correo.Trim().ToLowerInvariant();
        return Formato().IsMatch(normalizado) ? normalizado : throw new CorreoInvalidoException();
    }

    [GeneratedRegex(@"^[^@\s]+@[^@\s.]+(\.[^@\s.]+)+\z")]
    private static partial Regex Formato();
}
