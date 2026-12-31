using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;

namespace Certus.Api.Modules.Auth.Domain;

public static class TokenDeSesion
{
    private const int Bytes = 32;

    public static string Nuevo() => Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(Bytes));

    /// <summary>Lo único que se guarda: quien lea la base no puede usar las sesiones.</summary>
    public static string Hash(string token) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
}
