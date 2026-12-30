using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace Certus.Api.Modules.Auth.Domain;

/// <summary>
/// Hash PBKDF2-SHA256 con el formato de Python, `iteraciones$salt$digest`. Los antiguos, `salt$digest`, usan 100,000.
/// </summary>
public static class Contrasena
{
    public const int MinimoCaracteres = 8;
    public const int Iteraciones = 600_000; // Mínimo de OWASP.
    private const int IteracionesSinGuardar = 100_000;

    /// <summary>
    /// Se compara cuando el correo no tiene cuenta, para que el tiempo de respuesta no lo revele.
    /// </summary>
    public static readonly string HashSinCuenta = Cifrar(RandomNumberGenerator.GetHexString(32));

    public static string Cifrar(string contrasena)
    {
        var salt = RandomNumberGenerator.GetHexString(32, lowercase: true);
        return $"{Iteraciones}${salt}${Digest(contrasena, salt, Iteraciones)}";
    }

    /// <returns>false también si el hash guardado es ilegible.</returns>
    public static bool Coincide(string contrasena, string hash)
    {
        var (iteraciones, salt, digest) = hash.Split('$') switch
        {
            [var antiguoSalt, var antiguoDigest] => (IteracionesSinGuardar, antiguoSalt, antiguoDigest),
            [var guardadas, var suSalt, var suDigest] when int.TryParse(
                guardadas, NumberStyles.None, CultureInfo.InvariantCulture, out var numero) => (numero, suSalt, suDigest),
            _ => (0, "", ""),
        };
        if (iteraciones == 0)
        {
            return false;
        }

        var calculado = Digest(contrasena, salt, iteraciones);
        if (iteraciones < Iteraciones)
        {
            // El mismo trabajo total que un hash nuevo: el tiempo no debe revelar las cuentas antiguas.
            Digest(contrasena, salt, Iteraciones - iteraciones);
        }

        return CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(calculado), Encoding.UTF8.GetBytes(digest));
    }

    public static bool NecesitaRecalcularse(string hash) => !hash.StartsWith($"{Iteraciones}$", StringComparison.Ordinal);

    private static string Digest(string contrasena, string salt, int iteraciones) =>
        Convert.ToHexStringLower(Rfc2898DeriveBytes.Pbkdf2(
            Encoding.UTF8.GetBytes(contrasena),
            Encoding.UTF8.GetBytes(salt),
            iteraciones,
            HashAlgorithmName.SHA256,
            SHA256.HashSizeInBytes));
}
