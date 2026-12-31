using Certus.Api.Modules.Auth.Domain;
using Certus.Api.Shared;

namespace Certus.Api.Modules.Auth.Presentation;

public sealed record LoginRequest(string Email, string Password);

public sealed record RestablecerPasswordRequest(string Password);

/// <param name="PasswordNueva">De 8 a 128 caracteres, distinta de la actual.</param>
public sealed record CambiarPasswordRequest(string PasswordActual, string PasswordNueva);

/// <param name="Email">Si falta, se usa el correo empresarial del empleado.</param>
public sealed record OtorgarAccesoRequest(string Password, string? Email = null);

public sealed record UsuarioActualResponse(Guid IdUsuario);

public static class AuthEntrada
{
    public static async Task<LoginRequest> LeerLogin(HttpRequest peticion, CancellationToken cancelacion)
    {
        var entrada = await Entrada.DelCuerpo(peticion, cancelacion);
        var email = entrada.Correo("email", obligatorio: true);
        var contrasena = entrada.Contrasena("password", minimo: 1);
        entrada.Validar();
        return new LoginRequest(email!, contrasena!);
    }

    public static async Task<string> LeerContrasena(HttpRequest peticion, CancellationToken cancelacion)
    {
        var entrada = await Entrada.DelCuerpo(peticion, cancelacion);
        var contrasena = entrada.Contrasena("password", Contrasena.MinimoCaracteres);
        entrada.Validar();
        return contrasena!;
    }

    public static async Task<CambiarPasswordRequest> LeerCambio(HttpRequest peticion, CancellationToken cancelacion)
    {
        var entrada = await Entrada.DelCuerpo(peticion, cancelacion);
        var actual = entrada.Contrasena("password_actual", minimo: 1);
        var nueva = entrada.Contrasena("password_nueva", Contrasena.MinimoCaracteres);
        entrada.Validar();
        return new CambiarPasswordRequest(actual!, nueva!);
    }

    public static async Task<OtorgarAccesoRequest> LeerAcceso(HttpRequest peticion, CancellationToken cancelacion)
    {
        var entrada = await Entrada.DelCuerpo(peticion, cancelacion);
        var email = entrada.Correo("email");
        var contrasena = entrada.Contrasena("password", Contrasena.MinimoCaracteres);
        entrada.Validar();
        return new OtorgarAccesoRequest(contrasena!, email);
    }
}
