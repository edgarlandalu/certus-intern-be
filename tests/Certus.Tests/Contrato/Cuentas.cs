using static Certus.Tests.Contrato.Respuestas;

namespace Certus.Tests.Contrato;

/// <summary>Personas con acceso, para las pruebas que no pueden usar las cuentas compartidas.</summary>
public static class Cuentas
{
    public sealed record Cuenta(Guid Id, string Email, Guid IdEmpleado);

    public static string Unica() => $"c{Guid.NewGuid():N}"[..12];

    public static async Task<HttpClient> Entrar(string url, Cuenta cuenta) =>
        Backend.ConToken(url, await Backend.IniciarSesion(url, cuenta.Email.Split('@')[0]));

    public static async Task<Cuenta> CrearCuenta(HttpClient rh, string? nombre = null)
    {
        var empleado = await rh.Enviar("POST", "empleados/", """{"estatus":"A"}""").Espera(201);
        return await DarAcceso(rh, empleado.Id(), $"{nombre ?? Unica()}@prueba.certus.mx");
    }

    public static async Task<Cuenta> DarAcceso(HttpClient rh, Guid idEmpleado, string email)
    {
        var acceso = await rh.Enviar(
            "POST", $"empleados/{idEmpleado}/acceso", Json(new { email, password = "Prueba1234" })).Espera(201);
        return new Cuenta(acceso.Id("id_usuario"), email, idEmpleado);
    }

    /// <summary>Con el expediente se borra también la cuenta.</summary>
    public static async Task Borrar(HttpClient rh, params Cuenta[] cuentas)
    {
        foreach (var cuenta in cuentas)
        {
            await rh.Enviar("DELETE", $"empleados/{cuenta.IdEmpleado}").Espera(204);
        }
    }
}
