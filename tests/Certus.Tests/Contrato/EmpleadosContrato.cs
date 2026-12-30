using System.Text.Json;
using Xunit;
using static Certus.Tests.Contrato.Respuestas;

namespace Certus.Tests.Contrato;

[Collection(Backend.Coleccion)]
public sealed class EmpleadosContrato
{
    private const string Rh = "gerente.rh";
    private const string OtraRh = "rh";
    private const string SinPermiso = "coord.soporte";
    private const string CodigoRepetido = "El código de empleado ya está asignado";
    private const string ReferenciaInexistente = "El departamento, puesto, oficina o perfil indicado no existe";
    private const string Reservado =
        "Tu fecha de alta, estatus, puesto y departamento los debe cambiar otra persona de RH";
    private const string UltimoRh =
        "Es la última persona de RH con acceso; da ese rol y acceso a otra antes de continuar";

    private static readonly string[] Personales =
        ["genero", "fecha_nacimiento", "correo_personal", "alta_imss", "baja_imss"];

    [Theory(SkipTestWithoutData = true)]
    [MemberData(nameof(Backend.Todos), MemberType = typeof(Backend))]
    public async Task RH_administra_expedientes(string url)
    {
        using var rh = await Backend.Como(url, Rh);
        var codigo = Codigo();
        var departamento = await IdDepartamento(url, "soporte");
        var enviado = new Dictionary<string, object?>
        {
            ["codigo"] = codigo,
            ["credencial"] = "C-1",
            ["paterno"] = "Núñez",
            ["materno"] = "Peña",
            ["nombre"] = " Ana ", // Se guarda tal como llega, con espacios.
            ["estatus"] = "A",
            ["genero"] = "F",
            ["fecha_nacimiento"] = "1990-05-01",
            ["alta"] = "2020-01-05T08:30:00Z",
            ["alta_imss"] = "2020-01-06T00:00:00Z",
            ["baja"] = null,
            ["baja_imss"] = null,
            ["email"] = "ana@example.com",
            ["correo_empresarial"] = "ana@certus.test",
            ["correo_personal"] = "ana.personal@example.com",
            ["imagen"] = "/fotos/ana.png",
            ["id_departamento"] = departamento,
            ["id_puesto"] = null,
            ["id_oficina"] = null,
            ["contrato"] = -32768,
            ["id_perfil"] = null,
            ["envio_baja_sap"] = "S", // Los datos de SAP no se escriben desde la API.
        };

        var creado = await rh.Enviar("POST", "empleados/", Json(enviado)).Espera(201);
        var ruta = $"empleados/{creado.Id()}";
        EsReciente(creado.GetProperty("fecha"));
        enviado["id"] = creado.Id();
        enviado["fecha"] = creado.GetProperty("fecha");
        foreach (var vacio in new[]
        {
            "actualizacion", "json_envio_alta_sap", "json_respuesta_alta_sap", "envio_baja_sap", "fecha_envio_baja_sap",
            "respuesta_baja_sap",
        })
        {
            enviado[vacio] = null;
        }

        Igual(enviado, creado);

        await rh.Enviar("POST", "empleados/", Json(new { codigo = codigo.ToLowerInvariant(), id_puesto = IdInexistente }))
            .Rechaza(409, CodigoRepetido);
        var otro = $"empleados/{(await rh.Enviar("POST", "empleados/", "{}").Espera(201)).Id()}";
        await rh.Enviar("PATCH", otro, Json(new { codigo })).Rechaza(409, CodigoRepetido);
        await rh.Enviar("DELETE", otro).Espera(204);

        // Sin zona horaria se entiende UTC.
        var editado = await rh.Enviar(
                "PATCH", ruta, Json(new { codigo, materno = (string?)null, baja = "2026-01-05", estatus = "I" }))
            .Espera(200);
        EsReciente(editado.GetProperty("actualizacion"));
        var guardado = await rh.Enviar("GET", ruta).Espera(200);
        Assert.Equal("2026-01-05T00:00:00Z", guardado.GetProperty("baja").GetString());
        Assert.Equal("I", guardado.GetProperty("estatus").GetString());
        Assert.Equal(JsonValueKind.Null, guardado.GetProperty("materno").ValueKind);
        Assert.Equal(" Ana ", guardado.GetProperty("nombre").GetString());

        await rh.Enviar("DELETE", ruta).Espera(204);
        await rh.Enviar("DELETE", ruta).Rechaza(404, $"Empleado con id {creado.Id()} no encontrado");
        await rh.Enviar("GET", ruta).Rechaza(404, $"Empleado con id {creado.Id()} no encontrado");
    }

    [Theory(SkipTestWithoutData = true)]
    [MemberData(nameof(Backend.Todos), MemberType = typeof(Backend))]
    public async Task Cada_rol_ve_solo_su_alcance_y_sin_los_datos_reservados(string url)
    {
        using var rh = await Backend.Como(url, Rh);
        var id = (await rh.Enviar("POST", "empleados/", Json(new
        {
            nombre = "Eva",
            id_departamento = await IdDepartamento(url, "soporte"),
            genero = "F",
            fecha_nacimiento = "1990-05-01",
            correo_personal = "eva@example.com",
            alta_imss = "2020-01-06T00:00:00Z",
            baja_imss = "2021-01-06T00:00:00Z",
        })).Espera(201)).Id();
        try
        {
            foreach (var (cuenta, laVe, veDatosPersonales, soloASiMismo) in new[]
            {
                (Rh, true, true, false),
                ("gerente.it", true, false, false),
                ("coord.soporte", true, false, false),
                ("coord.desarrollo", false, false, false),
                ("soporte", false, false, true),
                ("direccion", false, false, true),
            })
            {
                using var cliente = await Backend.Como(url, cuenta);
                var propio = await Backend.IdEmpleado(cliente);
                var (lista, total) = await Listar(cliente);
                Assert.Equal(lista.Length, total);
                Assert.Equal(laVe, lista.Any(e => e.Id() == id));
                Assert.Contains(lista, e => e.Id() == propio);
                Assert.Equal(soloASiMismo, lista.Length == 1);

                if (!laVe)
                {
                    await cliente.Enviar("GET", $"empleados/{id}").Rechaza(404, $"Empleado con id {id} no encontrado");
                    continue;
                }

                var ficha = await cliente.Enviar("GET", $"empleados/{id}").Espera(200);
                foreach (var visto in new[] { ficha, lista.Single(e => e.Id() == id) })
                {
                    Assert.Equal("Eva", visto.GetProperty("nombre").GetString());
                    Assert.All(Personales, campo => Assert.Equal(
                        veDatosPersonales, visto.GetProperty(campo).ValueKind != JsonValueKind.Null));
                }
            }

            // Cada quien ve sus propios datos personales, aunque su jefe no.
            using var empleado = await Backend.Como(url, "soporte");
            using var jefe = await Backend.Como(url, "coord.soporte");
            var ruta = $"empleados/{await Backend.IdEmpleado(empleado)}";
            await rh.Enviar("PATCH", ruta, """{"genero":"F"}""").Espera(200);
            Assert.Equal("F", (await empleado.Enviar("GET", ruta).Espera(200)).GetProperty("genero").GetString());
            Assert.Null((await jefe.Enviar("GET", ruta).Espera(200)).GetProperty("genero").GetString());
        }
        finally
        {
            await rh.Enviar("DELETE", $"empleados/{id}").Espera(204);
        }
    }

    [Theory(SkipTestWithoutData = true)]
    [MemberData(nameof(Backend.Todos), MemberType = typeof(Backend))]
    public async Task El_alcance_sigue_la_jerarquia_y_las_jefaturas_por_puesto(string url)
    {
        using var rh = await Backend.Como(url, Rh);
        using var jefe = await Backend.Como(url, "coord.desarrollo");
        var ficha = await jefe.Enviar("GET", $"empleados/{await Backend.IdEmpleado(jefe)}").Espera(200);
        var superior = await IdDepartamento(url, "soporte");
        var departamento = (await rh.Enviar("POST", "departamentos/", Json(new { nombre = Unico() })).Espera(201)).Id();
        var id = (await rh.Enviar("POST", "empleados/", Json(new { id_departamento = departamento })).Espera(201)).Id();
        await LoVen(gerente: false, coordinador: false);

        // Sin persona nombrada, el jefe es quien ocupe el puesto.
        var porPuesto = await Nombrar(new { id_departamento = departamento, id_puesto = ficha.Id("id_puesto") });
        await LoVen(gerente: false, coordinador: true);
        await rh.Enviar("DELETE", $"departamentos-jefes/{porPuesto}").Espera(204);
        await LoVen(gerente: false, coordinador: false);

        // El gerente ve también lo que responde a sus departamentos, aunque se quede sin jefe.
        var nombrada = await Nombrar(new
        {
            id_departamento = departamento,
            id_puesto = ficha.Id("id_puesto"),
            id_empleado = await Backend.IdEmpleado(rh),
            id_departamento_responde = superior,
        });
        await LoVen(gerente: true, coordinador: false);
        await rh.Enviar("DELETE", $"departamentos-jefes/{nombrada}").Espera(204);
        await LoVen(gerente: true, coordinador: false);

        // La última fila manda: ya no responde a nadie.
        var suelta = await Nombrar(new { id_departamento = departamento, id_puesto = ficha.Id("id_puesto") });
        await rh.Enviar("DELETE", $"departamentos-jefes/{suelta}").Espera(204);
        await LoVen(gerente: false, coordinador: false);
        await rh.Enviar("DELETE", $"empleados/{id}").Espera(204);

        async Task<Guid> Nombrar(object jefatura) =>
            (await rh.Enviar("POST", "departamentos-jefes/", Json(jefatura)).Espera(201)).Id();

        async Task LoVen(bool gerente, bool coordinador)
        {
            await Ve("gerente.it", gerente);
            await Ve("coord.desarrollo", coordinador);
        }

        async Task Ve(string cuenta, bool esperado)
        {
            using var cliente = await Backend.Como(url, cuenta);
            await cliente.Enviar("GET", $"empleados/{id}").Espera(esperado ? 200 : 404);
            Assert.Equal(esperado, (await Listar(cliente)).Lista.Any(e => e.Id() == id));
        }
    }

    [Theory(SkipTestWithoutData = true)]
    [MemberData(nameof(Backend.Todos), MemberType = typeof(Backend))]
    public async Task Filtra_busca_y_pagina(string url)
    {
        using var rh = await Backend.Como(url, Rh);
        using var empleado = await Backend.Como(url, "soporte");
        var marca = Codigo();
        var departamento = await IdDepartamento(url, "soporte");
        var creados = new List<Guid>();
        foreach (var datos in new object[]
        {
            new { codigo = marca, nombre = "José", paterno = "Núñez", materno = $"A{marca}", estatus = "A" },
            new { nombre = "100%", paterno = $"B{marca}", estatus = "I", id_departamento = departamento },
            new { nombre = "Zoé", paterno = $"B{marca}", estatus = "A", id_departamento = departamento },
        })
        {
            creados.Add((await rh.Enviar("POST", "empleados/", Json(datos)).Espera(201)).Id());
        }

        try
        {
            var (jose, cien, zoe) = (creados[0], creados[1], creados[2]);
            await Encuentra($"buscar={marca}", cien, zoe, jose); // Por apellidos: B…, B…, Núñez.
            await Encuentra($"buscar=nunez%20JOSE%20{marca.ToLowerInvariant()}", jose);
            await Encuentra($"buscar=N%C3%BA%C3%B1ez%20{marca}", jose);
            await Encuentra($"buscar={marca}%20%25", cien); // Los comodines de SQL se buscan como texto.
            await Encuentra($"buscar={marca}%20_");
            await Encuentra($"buscar={marca}%20%5B1%5D");
            await Encuentra($"buscar={marca}&estatus=A", zoe, jose);
            await Encuentra($"buscar={marca}&id_departamento={departamento}&estatus=I", cien);

            Assert.Equal(3, await Pagina($"buscar={marca}&limit=2", cien, zoe));
            Assert.Equal(3, await Pagina($"buscar={marca}&limit=2&offset=2", jose));
            Assert.Equal(3, await Pagina($"buscar={marca}&limit=2&offset=50"));
            var (todos, _) = await Listar(rh);
            Assert.Equal(todos.Length, await Pagina("buscar=%20&offset=1", [.. todos.Skip(1).Select(e => e.Id())]));

            // El total tampoco revela a quien no se ve.
            Assert.Empty((await Listar(empleado, $"buscar={marca}&limit=1")).Lista);
            Assert.Equal(0, (await Listar(empleado, $"buscar={marca}&limit=1")).Total);
        }
        finally
        {
            foreach (var id in creados)
            {
                await rh.Enviar("DELETE", $"empleados/{id}").Espera(204);
            }
        }

        async Task Encuentra(string filtro, params Guid[] esperados) =>
            Assert.Equal(esperados.Length, await Pagina(filtro, esperados));

        async Task<int> Pagina(string filtro, params Guid[] esperados)
        {
            var (lista, total) = await Listar(rh, filtro);
            Assert.Equal(esperados, lista.Select(e => e.Id()));
            return total;
        }
    }

    [Theory(SkipTestWithoutData = true)]
    [MemberData(nameof(Backend.Todos), MemberType = typeof(Backend))]
    public async Task Rechaza_datos_invalidos_y_referencias_inexistentes(string url)
    {
        using var rh = await Backend.Como(url, Rh);
        const string Ruta = $"empleados/{IdInexistente}";
        (string Metodo, string Ruta, object Cuerpo, string[] Errores)[] casos =
        [
            ("POST", "empleados/", new
                {
                    codigo = new string('a', 11),
                    credencial = new string('a', 16),
                    paterno = new string('a', 51),
                    estatus = "B",
                    genero = "FF",
                    fecha_nacimiento = "2999-01-01",
                    email = new string('a', 151),
                    imagen = new string('a', 501),
                    contrato = 32768,
                },
                [
                    "body.codigo: String should have at most 10 characters",
                    "body.credencial: String should have at most 15 characters",
                    "body.paterno: String should have at most 50 characters",
                    "body.estatus: Input should be 'A' or 'I'",
                    "body.genero: String should have at most 1 character",
                    "body.fecha_nacimiento: Date should be in the past",
                    "body.email: String should have at most 150 characters",
                    "body.imagen: String should have at most 500 characters",
                    "body.contrato: Input should be less than or equal to 32767",
                ]),
            ("PATCH", Ruta, new { contrato = -32769 },
                ["body.contrato: Input should be greater than or equal to -32768"]),
            ("PATCH", Ruta, new { envio_baja_sap = "S" },
                ["body: Value error, Debe proporcionar al menos un campo para actualizar"]),
        ];
        foreach (var (metodo, ruta, cuerpo, errores) in casos)
        {
            await rh.Enviar(metodo, ruta, Json(cuerpo)).Rechaza(422, errores);
        }

        await rh.Enviar("PATCH", Ruta, """{"nombre":"x"}""").Rechaza(404, $"Empleado con id {IdInexistente} no encontrado");

        var id = (await rh.Enviar("POST", "empleados/", "{}").Espera(201)).Id();
        foreach (var campo in new[] { "id_departamento", "id_puesto", "id_oficina", "id_perfil" })
        {
            var referencia = Json(new Dictionary<string, string> { [campo] = IdInexistente });
            await rh.Enviar("POST", "empleados/", referencia).Rechaza(422, ReferenciaInexistente);
            await rh.Enviar("PATCH", $"empleados/{id}", referencia).Rechaza(422, ReferenciaInexistente);
        }

        await rh.Enviar("DELETE", $"empleados/{id}").Espera(204);

        await rh.Enviar("GET", $"empleados/?limit=0&offset=-1&buscar={new string('a', 101)}&estatus=B").Rechaza(
            422,
            "query.limit: Input should be greater than or equal to 1",
            "query.offset: Input should be greater than or equal to 0",
            "query.buscar: String should have at most 100 characters",
            "query.estatus: Input should be 'A' or 'I'");
        await rh.Enviar("GET", "empleados/?limit=101&offset=99999999999999999999").Rechaza(
            422,
            "query.limit: Input should be less than or equal to 100",
            "query.offset: Input should be less than or equal to 1000000");
        await rh.Enviar("GET", "empleados/?limit=x").Rechaza(
            422, "query.limit: Input should be a valid integer, unable to parse string as an integer");

        // El texto de estos errores varía; el frontend solo depende del campo.
        Assert.Equal(
            ["query.id_departamento"], Campos(await rh.Enviar("GET", "empleados/?id_departamento=abc").Espera(422)));
        Assert.Equal(["path.id_empleado"], Campos(await rh.Enviar("GET", "empleados/abc").Espera(422)));
        Assert.Equal(
            ["body.nombre", "body.fecha_nacimiento", "body.alta", "body.id_puesto"],
            Campos(await rh.Enviar(
                    "PATCH", Ruta, """{"nombre":5,"fecha_nacimiento":"abc","alta":"2020-13-01T00:00:00Z","id_puesto":"abc"}""")
                .Espera(422)));
    }

    [Theory(SkipTestWithoutData = true)]
    [MemberData(nameof(Backend.Todos), MemberType = typeof(Backend))]
    public async Task Exige_sesion_y_permiso_antes_de_validar(string url)
    {
        using var anonimo = Backend.Anonimo(url);
        using var sinPermiso = await Backend.Como(url, SinPermiso);
        const string Ruta = $"empleados/{IdInexistente}";

        await anonimo.Enviar("GET", "empleados/").Rechaza(401, "Not authenticated");
        await anonimo.Enviar("GET", Ruta).Rechaza(401, "Not authenticated");
        foreach (var (metodo, ruta) in new[] { ("POST", "empleados/"), ("PATCH", Ruta), ("DELETE", Ruta) })
        {
            await anonimo.Enviar(metodo, ruta, "{}").Rechaza(401, "Not authenticated");
            await sinPermiso.Enviar(metodo, ruta, "{}").Rechaza(403, "No tienes permiso para realizar esta acción");
        }
    }

    [Theory(SkipTestWithoutData = true)]
    [MemberData(nameof(Backend.Todos), MemberType = typeof(Backend))]
    public async Task Nadie_cambia_sus_datos_laborales_ni_se_borra_a_quien_tiene_historial(string url)
    {
        using var rh = await Backend.Como(url, Rh);
        var propio = $"empleados/{await Backend.IdEmpleado(rh)}";
        var actual = await rh.Enviar("GET", propio).Espera(200);

        foreach (var cambio in new[]
        {
            """{"alta":"1990-01-01T00:00:00Z"}""", """{"estatus":"I"}""", """{"id_puesto":null}""",
            """{"id_departamento":null}""",
        })
        {
            await rh.Enviar("PATCH", propio, cambio).Rechaza(403, Reservado);
        }

        // Reenviar el mismo valor no es un cambio.
        await rh.Enviar("PATCH", propio, Json(new
        {
            alta = actual.GetProperty("alta"),
            id_puesto = actual.GetProperty("id_puesto"),
            credencial = "1",
        })).Espera(200);

        var conHistorial = await Backend.IdEmpleado(await Backend.Como(url, "soporte"));
        await rh.Enviar("DELETE", $"empleados/{conHistorial}").Rechaza(
            409,
            $"El empleado {conHistorial} tiene historial de vacaciones o jefaturas; regístralo como baja en lugar de "
            + "borrarlo");
    }

    [Theory(SkipTestWithoutData = true)]
    [MemberData(nameof(Backend.Todos), MemberType = typeof(Backend))]
    public async Task No_se_pierde_a_la_ultima_persona_de_RH_y_borrarla_borra_su_cuenta(string url)
    {
        using var rh = await Backend.Como(url, Rh);
        var cuenta = $"nueva.{Codigo()}".ToLowerInvariant();
        var nueva = (await rh.Enviar("POST", "empleados/", Json(new
        {
            estatus = "A", correo_empresarial = $"{cuenta}@prueba.certus.mx",
        })).Espera(201)).Id();
        var ruta = $"empleados/{nueva}";
        var rolRh = (await rh.Enviar("GET", "roles/").Espera(200))
            .EnumerateArray().Single(r => r.GetProperty("nombre").GetString() == "RH").Id();
        await rh.Enviar("POST", $"{ruta}/acceso", """{"password":"Prueba1234"}""").Espera(201);
        await rh.Enviar("PUT", $"roles/{ruta}", Json(new { id_rol = rolRh })).Espera(200);
        using var ultima = Backend.ConToken(url, await Backend.IniciarSesion(url, cuenta));

        var otras = new List<string>();
        foreach (var otra in new[] { Rh, OtraRh })
        {
            otras.Add($"empleados/{await Backend.IdEmpleado(await Backend.Como(url, otra))}");
        }

        try
        {
            foreach (var otra in otras)
            {
                await ultima.Enviar("PATCH", otra, """{"estatus":"I"}""").Espera(200);
            }

            await ultima.Enviar("DELETE", ruta).Rechaza(409, UltimoRh);
        }
        finally
        {
            foreach (var otra in otras)
            {
                await ultima.Enviar("PATCH", otra, """{"estatus":"A"}""").Espera(200);
            }
        }

        await rh.Enviar("DELETE", ruta).Espera(204);
        await ultima.Enviar("GET", "empleados/").Rechaza(401, "Token inválido");
        using var anonimo = Backend.Anonimo(url);
        await anonimo.Enviar(
            "POST", "auth/login", Json(new { email = $"{cuenta}@prueba.certus.mx", password = "Prueba1234" })).Espera(401);
    }

    /// <summary>Con dos backends, cada persona usa uno distinto: el bloqueo debe servir entre ellos.</summary>
    [Theory(SkipTestWithoutData = true)]
    [MemberData(nameof(Backend.Todos), MemberType = typeof(Backend))]
    public async Task Dos_personas_de_RH_no_se_inactivan_a_la_vez(string url)
    {
        for (var ronda = 0; ronda < 5; ronda++)
        {
            using var una = Backend.ConToken(url, await Backend.IniciarSesion(url, Rh));
            using var otra = Backend.ConToken(Backend.Otro(url), await Backend.IniciarSesion(url, OtraRh));
            var (idUna, idOtra) = (await Backend.IdEmpleado(una), await Backend.IdEmpleado(otra));

            var respuestas = await Task.WhenAll(
                una.Enviar("PATCH", $"empleados/{idOtra}", """{"estatus":"I"}"""),
                otra.Enviar("PATCH", $"empleados/{idUna}", """{"estatus":"I"}"""));

            // A quien perdió se le niega por ser la última la otra persona, o porque ya no tiene acceso.
            var codigos = respuestas.Select(r => (int)r.StatusCode).ToArray();
            var (activa, inactiva) = codigos[0] == 200 ? (una, idOtra) : (otra, idUna);
            await activa.Enviar("PATCH", $"empleados/{inactiva}", """{"estatus":"A"}""").Espera(200);
            Assert.Single(codigos, 200);
            Assert.Contains(codigos.Single(c => c != 200), new[] { 401, 409 });
        }
    }

    [Theory(SkipTestWithoutData = true)]
    [MemberData(nameof(Backend.Todos), MemberType = typeof(Backend))]
    public async Task Altas_simultaneas_con_el_mismo_codigo_guardan_una_sola(string url)
    {
        using var rh = await Backend.Como(url, Rh);
        using var enOtro = await Backend.Como(Backend.Otro(url), Rh);
        var datos = Json(new { codigo = Codigo() });

        var respuestas = await Task.WhenAll(
            Enumerable.Range(0, 8).Select(n => (n % 2 == 0 ? rh : enOtro).Enviar("POST", "empleados/", datos)));

        Assert.Equal(Enumerable.Repeat(409, 7).Prepend(201), respuestas.Select(r => (int)r.StatusCode).Order());
        var creado = await Task.FromResult(respuestas.Single(r => (int)r.StatusCode == 201)).Espera(201);
        await rh.Enviar("DELETE", $"empleados/{creado.Id()}").Espera(204);
    }

    private static string Codigo() => $"C{Guid.NewGuid():N}"[..10].ToUpperInvariant();

    private static async Task<Guid> IdDepartamento(string url, string cuenta)
    {
        using var cliente = await Backend.Como(url, cuenta);
        return (await cliente.Enviar("GET", $"empleados/{await Backend.IdEmpleado(cliente)}").Espera(200))
            .Id("id_departamento");
    }

    private static async Task<(JsonElement[] Lista, int Total)> Listar(HttpClient cliente, string filtro = "")
    {
        var respuesta = await cliente.Enviar("GET", $"empleados/?{filtro}");
        var lista = await Task.FromResult(respuesta).Espera(200);
        return ([.. lista.EnumerateArray()], int.Parse(respuesta.Headers.GetValues("X-Total-Count").Single()));
    }
}
