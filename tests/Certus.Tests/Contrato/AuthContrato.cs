using Xunit;
using static Certus.Tests.Contrato.Cuentas;
using static Certus.Tests.Contrato.Respuestas;

namespace Certus.Tests.Contrato;

[Collection(Backend.Coleccion)]
public sealed class AuthContrato
{
    private const string Rh = "gerente.rh";
    private const string Inicial = "Prueba1234";
    private const string Incorrectas = "Correo o contraseña incorrectos";
    private const string Bloqueado =
        "Demasiados intentos fallidos. Espera 15 minutos o pide a RH que restablezca tu contraseña";

    [Theory(SkipTestWithoutData = true)]
    [MemberData(nameof(Backend.Todos), MemberType = typeof(Backend))]
    public async Task Entra_consulta_su_sesion_y_sale(string url)
    {
        using var rh = await Backend.Como(url, Rh);
        using var anonimo = Backend.Anonimo(url);
        var cuenta = await CrearCuenta(rh);

        // Los espacios y las mayúsculas del correo no importan.
        var sesion = await Login(anonimo, $" {cuenta.Email.ToUpperInvariant()} ", Inicial).Espera(200);
        Assert.Equal(
            ["token", "id_usuario", "expira_en", "debe_cambiar_password"], sesion.EnumerateObject().Select(c => c.Name));
        Assert.Equal(cuenta.Id, sesion.Id("id_usuario"));
        Assert.True(sesion.GetProperty("debe_cambiar_password").GetBoolean());
        Assert.EndsWith("Z", sesion.GetProperty("expira_en").GetString());
        Assert.InRange(
            sesion.GetProperty("expira_en").GetDateTimeOffset() - DateTimeOffset.UtcNow,
            TimeSpan.FromMinutes(475),
            TimeSpan.FromMinutes(485));

        // La sesión sirve en el otro backend, y salir de uno la cierra en ambos.
        var token = sesion.GetProperty("token").GetString()!;
        Assert.Equal(43, token.Length);
        using var suya = Backend.ConToken(url, token);
        using var suyaEnOtro = Backend.ConToken(Backend.Otro(url), token);
        Igual(new { id_usuario = cuenta.Id }, await suyaEnOtro.Enviar("GET", "auth/me").Espera(200));
        await suya.Enviar("POST", "auth/logout").Espera(204);
        await suya.Enviar("GET", "auth/me").Rechaza(401, "Token inválido");
        await suyaEnOtro.Enviar("GET", "auth/me").Rechaza(401, "Token inválido");
        await suya.Enviar("POST", "auth/logout").Espera(204); // Salir dos veces no es un error.

        await Borrar(rh, cuenta);
    }

    [Theory(SkipTestWithoutData = true)]
    [MemberData(nameof(Backend.Todos), MemberType = typeof(Backend))]
    public async Task Quien_no_esta_activo_no_entra_ni_conserva_la_sesion(string url)
    {
        using var rh = await Backend.Como(url, Rh);
        using var anonimo = Backend.Anonimo(url);
        var cuenta = await CrearCuenta(rh);
        using var suya = await Entrar(url, cuenta);

        await rh.Enviar("PATCH", $"empleados/{cuenta.IdEmpleado}", """{"estatus":"I"}""").Espera(200);
        await Login(anonimo, cuenta.Email, Inicial).Rechaza(401, Incorrectas);
        await suya.Enviar("GET", "auth/me").Rechaza(401, "El usuario ya no tiene acceso");

        await rh.Enviar("PATCH", $"empleados/{cuenta.IdEmpleado}", """{"estatus":"A"}""").Espera(200);
        await Login(anonimo, cuenta.Email, Inicial).Espera(200);
        await suya.Enviar("GET", "auth/me").Rechaza(401, "Token inválido");

        await Borrar(rh, cuenta);
    }

    /// <summary>Con dos backends, los fallos se reparten: la cuenta de intentos es la misma.</summary>
    [Theory(SkipTestWithoutData = true)]
    [MemberData(nameof(Backend.Todos), MemberType = typeof(Backend))]
    public async Task Cinco_fallos_bloquean_el_correo_exista_o_no(string url)
    {
        using var rh = await Backend.Como(url, Rh);
        using var anonimo = Backend.Anonimo(url);
        using var enOtro = Backend.Anonimo(Backend.Otro(url));
        var cuenta = await CrearCuenta(rh);

        // Entrar reinicia la cuenta de fallos.
        await Fallar(cuenta.Email, 4);
        await Login(anonimo, cuenta.Email, Inicial).Espera(200);

        foreach (var correo in new[] { cuenta.Email, $"{Unica()}@prueba.certus.mx" })
        {
            await Fallar(correo, 5);
            await Login(anonimo, correo, Inicial).Rechaza(429, Bloqueado);
            await Login(enOtro, correo.ToUpperInvariant(), Inicial).Rechaza(429, Bloqueado);
        }

        // Restablecer la contraseña quita el bloqueo.
        await Restablecer(rh, cuenta.Id, "Temporal123").Espera(204);
        await Login(anonimo, cuenta.Email, "Temporal123").Espera(200);

        await Borrar(rh, cuenta);

        async Task Fallar(string correo, int veces)
        {
            for (var n = 0; n < veces; n++)
            {
                await Login(n % 2 == 0 ? anonimo : enOtro, correo, "incorrecta").Rechaza(401, Incorrectas);
            }
        }
    }

    [Theory(SkipTestWithoutData = true)]
    [MemberData(nameof(Backend.Todos), MemberType = typeof(Backend))]
    public async Task Los_intentos_simultaneos_no_superan_el_limite(string url)
    {
        using var anonimo = Backend.Anonimo(url);
        using var enOtro = Backend.Anonimo(Backend.Otro(url));
        for (var ronda = 0; ronda < 3; ronda++)
        {
            var correo = $"{Unica()}@prueba.certus.mx";
            var respuestas = await Task.WhenAll(
                Enumerable.Range(0, 12).Select(n => Login(n % 2 == 0 ? anonimo : enOtro, correo, "incorrecta")));
            Assert.Equal(
                Enumerable.Repeat(401, 5).Concat(Enumerable.Repeat(429, 7)),
                respuestas.Select(r => (int)r.StatusCode).Order());
        }
    }

    [Theory(SkipTestWithoutData = true)]
    [MemberData(nameof(Backend.Todos), MemberType = typeof(Backend))]
    public async Task Cambiar_mi_contrasena_cierra_mis_demas_sesiones(string url)
    {
        using var rh = await Backend.Como(url, Rh);
        using var anonimo = Backend.Anonimo(url);
        var cuenta = await CrearCuenta(rh);
        using var actual = await Entrar(url, cuenta);
        using var otra = await Entrar(url, cuenta);

        await Cambiar("x", "Nueva12345").Rechaza(403, "La contraseña actual no es correcta");
        await Cambiar(Inicial, Inicial)
            .Rechaza(422, "body: Value error, La contraseña nueva debe ser distinta de la actual");
        await otra.Enviar("GET", "auth/me").Espera(200); // Ninguno de los dos cambió nada.

        // Con espacios y acentos: se guarda tal cual, y el otro backend la entiende.
        const string Nueva = " ñandú 🦤 ";
        await Cambiar(Inicial, Nueva).Espera(204);
        await actual.Enviar("GET", "auth/me").Espera(200);
        await otra.Enviar("GET", "auth/me").Rechaza(401, "Token inválido");
        await Login(anonimo, cuenta.Email, Inicial).Rechaza(401, Incorrectas);
        await Login(anonimo, cuenta.Email, Nueva.Trim()).Rechaza(401, Incorrectas);
        foreach (var backend in new[] { url, Backend.Otro(url) })
        {
            using var cliente = Backend.Anonimo(backend);
            var sesion = await Login(cliente, cuenta.Email, Nueva).Espera(200);
            Assert.False(sesion.GetProperty("debe_cambiar_password").GetBoolean());
        }

        await Borrar(rh, cuenta);

        Task<HttpResponseMessage> Cambiar(string password_actual, string password_nueva) =>
            actual.Enviar("PUT", "auth/me/password", Json(new { password_actual, password_nueva }));
    }

    [Theory(SkipTestWithoutData = true)]
    [MemberData(nameof(Backend.Todos), MemberType = typeof(Backend))]
    public async Task Restablecer_una_contrasena_cierra_solo_las_sesiones_de_esa_cuenta(string url)
    {
        using var rh = await Backend.Como(url, Rh);
        using var anonimo = Backend.Anonimo(url);
        var cuenta = await CrearCuenta(rh);
        using var suya = await Entrar(url, cuenta);

        await Restablecer(rh, cuenta.Id, "Temporal123").Espera(204);
        await suya.Enviar("GET", "auth/me").Rechaza(401, "Token inválido");
        await rh.Enviar("GET", "auth/me").Espera(200);
        await Login(anonimo, cuenta.Email, Inicial).Rechaza(401, Incorrectas);
        var sesion = await Login(anonimo, cuenta.Email, "Temporal123").Espera(200);
        Assert.True(sesion.GetProperty("debe_cambiar_password").GetBoolean());

        await Borrar(rh, cuenta);
        await Restablecer(rh, cuenta.Id, "Temporal123").Rechaza(404, $"Usuario con id {cuenta.Id} no encontrado");
    }

    [Theory(SkipTestWithoutData = true)]
    [MemberData(nameof(Backend.Todos), MemberType = typeof(Backend))]
    public async Task Da_acceso_a_un_empleado_activo(string url)
    {
        using var rh = await Backend.Como(url, Rh);
        var marca = Unica();
        var conCorreo = await Empleado(new { estatus = "A", correo_empresarial = $"Ana.{marca}@Certus.MX" });
        var sinCorreo = await Empleado(new { estatus = "A" });
        var inactivo = await Empleado(new { estatus = "I", correo_empresarial = $"{marca}@certus.mx" });
        var sinEstatus = await Empleado(new { correo_empresarial = $"{marca}@certus.mx" });

        var acceso = await Dar(conCorreo, null).Espera(201);
        Igual(new { id_usuario = acceso.Id("id_usuario"), email = $"ana.{marca}@certus.mx" }, acceso);

        await Dar(conCorreo, $"otro.{marca}@certus.mx").Rechaza(409, "El empleado ya tiene acceso");
        await Dar(sinCorreo, null).Rechaza(422, "El empleado no tiene correo empresarial; envía el campo email");
        await Dar(sinCorreo, $"ANA.{marca}@certus.mx").Rechaza(409, "Ya existe un usuario con ese correo");
        foreach (var id in new[] { inactivo, sinEstatus })
        {
            await Dar(id, null).Rechaza(409, "El empleado no está activo; cambia su estatus a A antes de darle acceso");
        }

        Igual($"luis.{marca}@certus.mx", (await Dar(sinCorreo, $"Luis.{marca}@certus.mx").Espera(201)).GetProperty("email"));

        foreach (var id in new[] { conCorreo, sinCorreo, inactivo, sinEstatus })
        {
            await rh.Enviar("DELETE", $"empleados/{id}").Espera(204);
        }

        await Dar(conCorreo, null).Rechaza(404, $"Empleado con id {conCorreo} no encontrado");

        async Task<Guid> Empleado(object datos) => (await rh.Enviar("POST", "empleados/", Json(datos)).Espera(201)).Id();

        Task<HttpResponseMessage> Dar(Guid id, string? email) =>
            rh.Enviar("POST", $"empleados/{id}/acceso", Json(new { email, password = Inicial }));
    }

    /// <summary>Con dos backends, la mitad de las peticiones va a cada uno.</summary>
    [Theory(SkipTestWithoutData = true)]
    [MemberData(nameof(Backend.Todos), MemberType = typeof(Backend))]
    public async Task Un_empleado_no_recibe_dos_cuentas_a_la_vez(string url)
    {
        using var rh = await Backend.Como(url, Rh);
        using var enOtro = await Backend.Como(Backend.Otro(url), Rh);
        for (var ronda = 0; ronda < 3; ronda++)
        {
            var empleado = (await rh.Enviar("POST", "empleados/", """{"estatus":"A"}""").Espera(201)).Id();
            var respuestas = await Task.WhenAll(Enumerable.Range(0, 6).Select(n => (n % 2 == 0 ? rh : enOtro).Enviar(
                "POST",
                $"empleados/{empleado}/acceso",
                Json(new { email = $"{Unica()}@prueba.certus.mx", password = Inicial }))));
            Assert.Equal(Enumerable.Repeat(409, 5).Prepend(201), respuestas.Select(r => (int)r.StatusCode).Order());
            await rh.Enviar("DELETE", $"empleados/{empleado}").Espera(204);
        }
    }

    [Theory(SkipTestWithoutData = true)]
    [MemberData(nameof(Backend.Todos), MemberType = typeof(Backend))]
    public async Task Rechaza_datos_invalidos(string url)
    {
        using var rh = await Backend.Como(url, Rh);
        using var anonimo = Backend.Anonimo(url);
        var (corta, larga) = ("1234567", new string('x', 129));
        const string Restablecimiento = $"auth/usuarios/{IdInexistente}/password";
        const string Acceso = $"empleados/{IdInexistente}/acceso";

        await Campo(anonimo, "POST", "auth/login", "{}", "body.email", "body.password");
        await Campo(anonimo, "POST", "auth/login", """{"email":null,"password":null}""", "body.email", "body.password");
        await Campo(anonimo, "POST", "auth/login", """{"email":"ana","password":""}""", "body.email", "body.password");
        await Campo(anonimo, "POST", "auth/login", Json(new { email = "ana@certus.mx", password = larga }), "body.password");
        await Campo(rh, "PUT", "auth/me/password", "{}", "body.password_actual", "body.password_nueva");
        await Campo(
            rh,
            "PUT",
            "auth/me/password",
            Json(new { password_actual = larga, password_nueva = corta }),
            "body.password_actual",
            "body.password_nueva");
        foreach (var password in new object[] { corta, larga, "🦤🦤🦤🦤", 12345678 })
        {
            await Campo(rh, "PUT", Restablecimiento, Json(new { password }), "body.password");
            await Campo(rh, "POST", Acceso, Json(new { email = "ana", password }), "body.email", "body.password");
        }

        await Campo(rh, "PUT", "auth/usuarios/abc/password", Json(new { password = Inicial }), "path.id_usuario");
        await Campo(rh, "POST", "empleados/abc/acceso", Json(new { password = Inicial }), "path.id_empleado");

        static async Task Campo(HttpClient cliente, string metodo, string ruta, string cuerpo, params string[] campos) =>
            Assert.Equal(campos, Campos(await cliente.Enviar(metodo, ruta, cuerpo).Espera(422)));
    }

    [Theory(SkipTestWithoutData = true)]
    [MemberData(nameof(Backend.Todos), MemberType = typeof(Backend))]
    public async Task Exige_sesion_y_permiso(string url)
    {
        using var anonimo = Backend.Anonimo(url);
        var valida = Json(new { password = Inicial, password_actual = "x", password_nueva = Inicial });
        var deRh = new[]
        {
            ("PUT", $"auth/usuarios/{IdInexistente}/password"), ("POST", $"empleados/{IdInexistente}/acceso"),
        };
        foreach (var (metodo, ruta) in deRh.Concat([("GET", "auth/me"), ("POST", "auth/logout"), ("PUT", "auth/me/password")]))
        {
            await anonimo.Enviar(metodo, ruta, valida).Rechaza(401, "Not authenticated");
        }

        foreach (var cuenta in new[] { "direccion", "gerente.it", "coord.soporte", "soporte" })
        {
            using var cliente = await Backend.Como(url, cuenta);
            foreach (var (metodo, ruta) in deRh)
            {
                await cliente.Enviar(metodo, ruta, valida).Rechaza(403, "No tienes permiso para realizar esta acción");
            }
        }
    }

    /// <summary>En Python puede quedar abierta la sesión de quien entra con la contraseña que RH está sustituyendo.</summary>
    [Theory(SkipTestWithoutData = true)]
    [MemberData(nameof(Backend.Todos), MemberType = typeof(Backend))]
    public async Task Restablecer_mientras_alguien_entra_no_deja_su_sesion_abierta(string url)
    {
        Assert.SkipUnless(await Backend.EsCSharp(url), "Python no lo garantiza");
        using var anonimo = Backend.Anonimo(url);
        using var rh = await Backend.Como(url, Rh);
        using var rhEnOtro = await Backend.Como(Backend.Otro(url), Rh);
        var cuenta = await CrearCuenta(rh);
        var anterior = Inicial;
        for (var ronda = 0; ronda < 12; ronda++)
        {
            var nueva = $"Temporal{ronda:000}";
            var entrada = Login(anonimo, cuenta.Email, anterior);
            await Restablecer(ronda % 2 == 0 ? rh : rhEnOtro, cuenta.Id, nueva).Espera(204);
            var respuesta = await entrada;
            if ((int)respuesta.StatusCode == 200)
            {
                var token = (await Task.FromResult(respuesta).Espera(200)).GetProperty("token").GetString()!;
                using var suya = Backend.ConToken(url, token);
                await suya.Enviar("GET", "auth/me").Espera(401);
            }
            else
            {
                await Task.FromResult(respuesta).Rechaza(401, Incorrectas);
            }

            anterior = nueva;
            await Login(anonimo, cuenta.Email, nueva).Espera(200);
        }

        await Borrar(rh, cuenta);
    }

    private static Task<HttpResponseMessage> Login(HttpClient cliente, string email, string password) =>
        cliente.Enviar("POST", "auth/login", Json(new { email, password }));

    private static Task<HttpResponseMessage> Restablecer(HttpClient rh, Guid idUsuario, string password) =>
        rh.Enviar("PUT", $"auth/usuarios/{idUsuario}/password", Json(new { password }));
}
