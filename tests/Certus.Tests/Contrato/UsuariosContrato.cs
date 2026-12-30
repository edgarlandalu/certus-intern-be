using Xunit;
using static Certus.Tests.Contrato.Respuestas;

namespace Certus.Tests.Contrato;

[Collection(Backend.Coleccion)]
public sealed class UsuariosContrato
{
    private const string Rh = "gerente.rh";
    private const string OtraRh = "rh";
    private const string CorreoRepetido = "El correo electrónico ya está registrado";
    private const string UltimoRh =
        "Es la última persona de RH con acceso; da ese rol y acceso a otra antes de continuar";

    [Theory(SkipTestWithoutData = true)]
    [MemberData(nameof(Backend.Todos), MemberType = typeof(Backend))]
    public async Task RH_administra_las_cuentas(string url)
    {
        using var rh = await Backend.Como(url, Rh);
        var (una, otra) = (await CrearCuenta(rh), await CrearCuenta(rh));
        var ruta = $"usuarios/{una.Id}";
        Igual(new { id = una.Id, email = una.Email, id_empleado = una.IdEmpleado }, await rh.Enviar("GET", ruta).Espera(200));

        var correo = $"Nuevo.{una.Email}";
        var editada = await Cambiar(rh, una.Id, $" {correo.ToUpperInvariant()} ").Espera(200);
        Igual(new { id = una.Id, email = correo.ToLowerInvariant(), id_empleado = una.IdEmpleado }, editada);
        Igual(editada, await rh.Enviar("GET", ruta).Espera(200));

        await Cambiar(rh, una.Id, correo).Espera(200); // El suyo no cuenta como repetido.
        await Cambiar(rh, una.Id, otra.Email.ToUpperInvariant()).Rechaza(409, CorreoRepetido);

        // Entra con el correo nuevo, y borrar su cuenta cierra la sesión pero conserva el expediente.
        using var suya = Backend.ConToken(url, await Backend.IniciarSesion(url, correo.Split('@')[0]));
        await suya.Enviar("GET", "roles/").Espera(200);
        await rh.Enviar("DELETE", ruta).Espera(204);
        await suya.Enviar("GET", "roles/").Rechaza(401, "Token inválido");
        await rh.Enviar("GET", $"empleados/{una.IdEmpleado}").Espera(200);

        var noExiste = $"Usuario con id {una.Id} no encontrado";
        await rh.Enviar("GET", ruta).Rechaza(404, noExiste);
        await rh.Enviar("DELETE", ruta).Rechaza(404, noExiste);
        await Cambiar(rh, una.Id, otra.Email).Rechaza(404, noExiste);

        await Borrar(rh, una, otra);
    }

    [Theory(SkipTestWithoutData = true)]
    [MemberData(nameof(Backend.Todos), MemberType = typeof(Backend))]
    public async Task Filtra_busca_y_pagina(string url)
    {
        using var rh = await Backend.Como(url, Rh);
        var marca = Unica();
        var (b, a, c) = (
            await CrearCuenta(rh, $"b_{marca}"), await CrearCuenta(rh, $"a.{marca}"), await CrearCuenta(rh, $"ñ.{marca}"));

        Assert.Equal(3, await Lista($"buscar={marca.ToUpperInvariant()}", a, b, c));
        Assert.Equal(1, await Lista($"buscar=n.{marca}", c)); // Sin distinguir acentos.
        Assert.Equal(1, await Lista($"buscar=CERTUS%20b_{marca}", b)); // Por palabras; los comodines son texto.
        Assert.Equal(3, await Lista($"buscar={marca}&limit=2", a, b));
        Assert.Equal(3, await Lista($"buscar={marca}&limit=2&offset=2", c));
        Assert.Equal(3, await Lista($"buscar={marca}&limit=2&offset=50"));
        Assert.Equal(1, await Lista($"id_empleado={b.IdEmpleado}&limit=1&offset=0", b));
        Assert.Equal(0, await Lista($"id_empleado={b.IdEmpleado}&buscar=a.{marca}"));
        Assert.Equal(0, await Lista($"id_empleado={IdInexistente}"));

        var todas = await rh.Enviar("GET", "usuarios/").Espera(200);
        Assert.All(todas.EnumerateArray(), cuenta =>
            Assert.Equal(["id", "email", "id_empleado"], cuenta.EnumerateObject().Select(campo => campo.Name)));

        await Borrar(rh, a, b, c);

        async Task<int> Lista(string filtro, params Cuenta[] esperadas)
        {
            var respuesta = await rh.Enviar("GET", $"usuarios/?{filtro}");
            var lista = await Task.FromResult(respuesta).Espera(200);
            Assert.Equal(esperadas.Select(e => e.Id), lista.EnumerateArray().Select(e => e.Id()));
            return int.Parse(respuesta.Headers.GetValues("X-Total-Count").Single());
        }
    }

    [Theory(SkipTestWithoutData = true)]
    [MemberData(nameof(Backend.Todos), MemberType = typeof(Backend))]
    public async Task Solo_acepta_correos_validos(string url)
    {
        using var rh = await Backend.Como(url, Rh);
        var cuenta = await CrearCuenta(rh);
        var marca = Unica();

        foreach (var valido in new[]
        {
            $"{marca}+x@certus.mx", $"{marca}!#$%&'*+/=?^_`{{|}}~-@certus.mx", $"ñandú.{marca}@certus.mx",
            $"{marca}@ñandú.mx", $"{marca}@xn--and-6ma2c.mx", $"{marca}@a-b.example.com",
            $"{marca}{new string('a', 60)}@certus.mx", $"{marca}@{new string('b', 63)}.mx",
        })
        {
            var guardado = (await Cambiar(rh, cuenta.Id, valido).Espera(200)).GetProperty("email").GetString();
            Assert.Equal(valido.Replace("xn--and-6ma2c", "ñandú"), guardado);
        }

        foreach (var invalido in new object[]
        {
            "", "ana", "ana@", "@certus.mx", "ana@certus", "ana@localhost", "ana..b@certus.mx", ".ana@certus.mx",
            "ana.@certus.mx", "ana b@certus.mx", "ana@certus..mx", "ana@-certus.mx", "ana@certus-.mx", "ana@certus.mx.",
            "ana@ab--c.mx", "\"a b\"@certus.mx", "a@b@certus.mx", "ana@x_y.mx", "ana@certus.1", "ana@[127.0.0.1]",
            "ana@certus.test", "ana@certus.local", "ana@certus.invalid", "ana@certus.mx\n", "ana\u200b@certus.mx",
            "ana@xn--a.mx", "ana@\u2603.mx", $"a@{new string('b', 64)}.mx", $"{new string('a', 245)}@certus.mx",
            $"{new string('ñ', 123)}@certus.mx", 5,
        })
        {
            Assert.Equal(["body.email"], Campos(await Cambiar(rh, cuenta.Id, invalido).Espera(422)));
        }

        await Borrar(rh, cuenta);
    }

    [Theory(SkipTestWithoutData = true)]
    [MemberData(nameof(Backend.Todos), MemberType = typeof(Backend))]
    public async Task Rechaza_cambios_vacios_y_parametros_invalidos(string url)
    {
        using var rh = await Backend.Como(url, Rh);
        const string Ruta = $"usuarios/{IdInexistente}";
        const string SinCambios = "body: Value error, Debe proporcionar al menos un campo para actualizar";

        await rh.Enviar("PATCH", Ruta, "{}").Rechaza(422, SinCambios);
        await rh.Enviar("PATCH", Ruta, """{"id_empleado":null,"password":"x"}""").Rechaza(422, SinCambios);
        await rh.Enviar("PATCH", Ruta, """{"email":null}""")
            .Rechaza(422, "body: Value error, El campo email no puede ser nulo");
        Assert.Equal(["path.usuario_id"], Campos(await rh.Enviar("GET", "usuarios/abc").Espera(422)));
        Assert.Equal(
            ["query.limit", "query.offset", "query.buscar", "query.id_empleado"],
            Campos(await rh.Enviar(
                "GET", $"usuarios/?limit=0&offset=-1&buscar={new string('a', 101)}&id_empleado=abc").Espera(422)));
    }

    [Theory(SkipTestWithoutData = true)]
    [MemberData(nameof(Backend.Todos), MemberType = typeof(Backend))]
    public async Task Exige_sesion_y_permiso_antes_de_validar(string url)
    {
        using var anonimo = Backend.Anonimo(url);
        const string Ruta = $"usuarios/{IdInexistente}";
        foreach (var (metodo, ruta) in new[] { ("GET", "usuarios/"), ("GET", Ruta), ("PATCH", Ruta), ("DELETE", Ruta) })
        {
            await anonimo.Enviar(metodo, ruta, "{}").Rechaza(401, "Not authenticated");
            foreach (var cuenta in new[] { "direccion", "gerente.it", "coord.soporte", "soporte" })
            {
                using var cliente = await Backend.Como(url, cuenta);
                await cliente.Enviar(metodo, ruta, "{}").Rechaza(403, "No tienes permiso para realizar esta acción");
            }
        }
    }

    /// <summary>Con dos backends, la mitad de las peticiones va a cada uno.</summary>
    [Theory(SkipTestWithoutData = true)]
    [MemberData(nameof(Backend.Todos), MemberType = typeof(Backend))]
    public async Task Dos_cuentas_no_toman_el_mismo_correo_a_la_vez(string url)
    {
        using var rh = await Backend.Como(url, Rh);
        using var enOtro = await Backend.Como(Backend.Otro(url), Rh);
        var (una, otra) = (await CrearCuenta(rh), await CrearCuenta(rh));

        for (var ronda = 0; ronda < 5; ronda++)
        {
            var correo = $"{Unica()}@certus.mx";
            var respuestas = await Task.WhenAll(Cambiar(rh, una.Id, correo), Cambiar(enOtro, otra.Id, correo));
            Assert.Equal([200, 409], respuestas.Select(r => (int)r.StatusCode).Order());
        }

        await Borrar(rh, una, otra);
    }

    /// <summary>Con dos backends, cada persona usa uno distinto: el bloqueo debe servir entre ellos.</summary>
    [Theory(SkipTestWithoutData = true)]
    [MemberData(nameof(Backend.Todos), MemberType = typeof(Backend))]
    public async Task No_se_borra_la_cuenta_de_la_ultima_persona_de_RH(string url)
    {
        using var rh = await Backend.Como(url, Rh);
        using var rhEnOtro = await Backend.Como(Backend.Otro(url), OtraRh);
        var habituales = new[] { await Backend.IdEmpleado(rh), await Backend.IdEmpleado(rhEnOtro) };
        var rolRh = (await rh.Enviar("GET", "roles/").Espera(200))
            .EnumerateArray().Single(r => r.GetProperty("nombre").GetString() == "RH").Id();
        var cuentas = new[] { await CrearCuenta(rh), await CrearCuenta(rh) };
        foreach (var cuenta in cuentas)
        {
            await rh.Enviar("PUT", $"roles/empleados/{cuenta.IdEmpleado}", Json(new { id_rol = rolRh })).Espera(200);
        }

        var activa = await Entrar(url, cuentas[0]);
        try
        {
            await CambiarEstatus("I");
            for (var ronda = 0; ronda < 5; ronda++)
            {
                var una = await Entrar(url, cuentas[0]);
                var otra = await Entrar(Backend.Otro(url), cuentas[1]);
                var respuestas = await Task.WhenAll(
                    una.Enviar("DELETE", $"usuarios/{cuentas[1].Id}"),
                    otra.Enviar("DELETE", $"usuarios/{cuentas[0].Id}"));

                var codigos = respuestas.Select(r => (int)r.StatusCode).ToArray();
                var (ultima, borrada) = codigos[0] == 204 ? (0, 1) : (1, 0);
                activa = ultima == 0 ? una : otra;

                // A quien perdió se le niega por ser la última la otra persona, o porque su cuenta ya no existe: antes
                // de revisar la sesión (401) o entre la sesión y el rol (403).
                Assert.Single(codigos, 204);
                Assert.Contains(codigos.Single(codigo => codigo != 204), new[] { 401, 403, 409 });

                await activa.Enviar("DELETE", $"usuarios/{cuentas[ultima].Id}").Rechaza(409, UltimoRh);
                cuentas[borrada] = await DarAcceso(activa, cuentas[borrada].IdEmpleado, cuentas[borrada].Email);
            }
        }
        finally
        {
            await CambiarEstatus("A");
        }

        await Borrar(rh, cuentas);

        async Task CambiarEstatus(string estatus)
        {
            foreach (var habitual in habituales)
            {
                await activa.Enviar("PATCH", $"empleados/{habitual}", Json(new { estatus })).Espera(200);
            }
        }
    }

    private sealed record Cuenta(Guid Id, string Email, Guid IdEmpleado);

    private static string Unica() => $"c{Guid.NewGuid():N}"[..12];

    private static Task<HttpResponseMessage> Cambiar(HttpClient cliente, Guid id, object email) =>
        cliente.Enviar("PATCH", $"usuarios/{id}", Json(new { email }));

    private static async Task<HttpClient> Entrar(string url, Cuenta cuenta) =>
        Backend.ConToken(url, await Backend.IniciarSesion(url, cuenta.Email.Split('@')[0]));

    private static async Task<Cuenta> CrearCuenta(HttpClient rh, string? nombre = null)
    {
        var empleado = await rh.Enviar("POST", "empleados/", """{"estatus":"A"}""").Espera(201);
        return await DarAcceso(rh, empleado.Id(), $"{nombre ?? Unica()}@prueba.certus.mx");
    }

    private static async Task<Cuenta> DarAcceso(HttpClient rh, Guid idEmpleado, string email)
    {
        var acceso = await rh.Enviar(
            "POST", $"empleados/{idEmpleado}/acceso", Json(new { email, password = "Prueba1234" })).Espera(201);
        return new Cuenta(acceso.Id("id_usuario"), email, idEmpleado);
    }

    /// <summary>Con el expediente se borra también la cuenta.</summary>
    private static async Task Borrar(HttpClient rh, params Cuenta[] cuentas)
    {
        foreach (var cuenta in cuentas)
        {
            await rh.Enviar("DELETE", $"empleados/{cuenta.IdEmpleado}").Espera(204);
        }
    }
}
