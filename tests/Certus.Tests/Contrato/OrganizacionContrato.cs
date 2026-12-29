using System.Text.Json;
using Xunit;

namespace Certus.Tests.Contrato;

[Collection(Backend.Coleccion)]
public sealed class OrganizacionContrato
{
    private const string Rh = "gerente.rh";
    private const string SinPermiso = "coord.soporte";
    private const string IdInexistente = "00000000-0000-0000-0000-000000000000";

    [Theory(SkipTestWithoutData = true)]
    [MemberData(nameof(Backend.Todos), MemberType = typeof(Backend))]
    public async Task RH_administra_departamentos_y_puestos(string url)
    {
        using var rh = await Backend.Como(url, Rh);
        using var lector = await Backend.Como(url, SinPermiso);
        var (nombre, otro) = (Unico(), Unico());

        var departamento = await rh.Enviar("POST", "departamentos/", Json(new { nombre = $" {nombre} " })).Espera(201);
        var id = departamento.Id();
        Respuestas.Igual(new { id, nombre, descripcion = (string?)null }, departamento);
        await rh.Enviar("POST", "departamentos/", Json(new { nombre = nombre.ToUpperInvariant() }))
            .Rechaza(409, "El nombre del departamento ya está registrado");
        var segundo = await rh.Enviar("POST", "departamentos/", Json(new { nombre = otro })).Espera(201);
        await rh.Enviar("PATCH", $"departamentos/{segundo.Id()}", Json(new { nombre }))
            .Rechaza(409, "El nombre del departamento ya está registrado");
        await rh.Enviar("PATCH", $"departamentos/{id}", """{"descripcion":"Ñandú"}""").Espera(200);
        await EsElGuardado("departamentos", new { id, nombre, descripcion = "Ñandú" });

        var puesto = await rh.Enviar("POST", "puestos/", Json(new { nombre, nivel = 3, descripcion = "x" })).Espera(201);
        var idPuesto = puesto.Id();
        await rh.Enviar("POST", "puestos/", Json(new { nombre, nivel = 1 }))
            .Rechaza(409, "El nombre del puesto ya está registrado");
        await rh.Enviar("PATCH", $"puestos/{idPuesto}", """{"nivel":1000,"descripcion":null}""").Espera(200);
        await EsElGuardado("puestos", new { id = idPuesto, nombre, nivel = 1000, descripcion = (string?)null });

        foreach (var ruta in new[] { $"departamentos/{id}", $"departamentos/{segundo.Id()}", $"puestos/{idPuesto}" })
        {
            await rh.Enviar("DELETE", ruta).Espera(204);
            await rh.Enviar("DELETE", ruta).Espera(404);
            await rh.Enviar("GET", ruta).Espera(404);
        }

        async Task EsElGuardado(string catalogo, object esperado)
        {
            var guardado = JsonSerializer.SerializeToElement(esperado);
            Respuestas.Igual(esperado, await lector.Enviar("GET", $"{catalogo}/{guardado.Id()}").Espera(200));
            Assert.Contains(
                (await lector.Enviar("GET", $"{catalogo}/").Espera(200)).EnumerateArray(),
                registro => JsonElement.DeepEquals(guardado, registro));
        }
    }

    [Theory(SkipTestWithoutData = true)]
    [MemberData(nameof(Backend.Todos), MemberType = typeof(Backend))]
    public async Task Una_oficina_en_uso_no_se_borra_y_su_fecha_no_cambia(string url)
    {
        using var rh = await Backend.Como(url, Rh);
        var empleado = $"empleados/{await Backend.IdEmpleado(await Backend.Como(url, "desarrollo"))}";
        var oficina = await rh.Enviar("POST", "oficinas/", """{"nombre":"Norte"}""").Espera(201);
        var ruta = $"oficinas/{oficina.Id()}";
        EsReciente(oficina.GetProperty("fecha"));

        var editada = await rh.Enviar("PATCH", ruta, """{"nombre":"Sur","fecha":"2000-01-01T00:00:00Z"}""").Espera(200);
        Assert.Equal("Sur", editada.GetProperty("nombre").GetString());
        EsReciente(editada.GetProperty("fecha"));

        await rh.Enviar("PATCH", empleado, Json(new { id_oficina = oficina.Id() })).Espera(200);
        await rh.Enviar("DELETE", ruta).Rechaza(
            409, "La oficina está en uso por empleados, perfiles o jefaturas; quítalo de ahí primero");
        await rh.Enviar("GET", ruta).Espera(200);

        await rh.Enviar("PATCH", empleado, """{"id_oficina":null}""").Espera(200);
        await rh.Enviar("DELETE", ruta).Espera(204);
    }

    [Theory(SkipTestWithoutData = true)]
    [MemberData(nameof(Backend.Todos), MemberType = typeof(Backend))]
    public async Task Una_jefatura_cambia_a_quien_ve_el_jefe_hasta_su_baja(string url)
    {
        using var rh = await Backend.Como(url, Rh);
        using var jefe = await Backend.Como(url, SinPermiso);
        var idJefe = await Backend.IdEmpleado(jefe);
        var idSubordinado = await Backend.IdEmpleado(await Backend.Como(url, "desarrollo"));
        var idDepartamento =
            (await rh.Enviar("GET", $"empleados/{idSubordinado}").Espera(200)).Id("id_departamento");
        var idPuesto = (await rh.Enviar("GET", $"empleados/{idJefe}").Espera(200)).Id("id_puesto");
        var datos = Json(new { id_departamento = idDepartamento, id_puesto = idPuesto, id_empleado = idJefe });
        await jefe.Enviar("GET", $"empleados/{idSubordinado}").Espera(404);

        var jefatura = await rh.Enviar("POST", "departamentos-jefes/", datos).Espera(201);
        try
        {
            EsReciente(jefatura.GetProperty("fecha_alta"));
            Respuestas.Igual(
                new
                {
                    id = jefatura.Id(),
                    id_departamento = idDepartamento,
                    id_puesto = idPuesto,
                    id_departamento_responde = (Guid?)null,
                    id_empleado = idJefe,
                    fecha_alta = jefatura.GetProperty("fecha_alta"),
                    estatus = "A",
                },
                jefatura);
            await jefe.Enviar("GET", $"empleados/{idSubordinado}").Espera(200);
            await rh.Enviar("POST", "departamentos-jefes/", datos)
                .Rechaza(409, "Ese jefe ya tiene una jefatura vigente en el departamento");
            await rh.Enviar("DELETE", $"departamentos/{idDepartamento}").Rechaza(
                409, "El departamento está en uso por empleados, perfiles o jefaturas; quítalo de ahí primero");
            await rh.Enviar("DELETE", $"puestos/{idPuesto}").Rechaza(
                409, "El puesto está en uso por empleados, perfiles o jefaturas; quítalo de ahí primero");
        }
        finally
        {
            await rh.Enviar("DELETE", $"departamentos-jefes/{jefatura.Id()}").Espera(204);
        }

        await jefe.Enviar("GET", $"empleados/{idSubordinado}").Espera(404);
        var guardada = (await jefe.Enviar("GET", "departamentos-jefes/").Espera(200))
            .EnumerateArray().Single(fila => fila.Id() == jefatura.Id());
        Assert.Equal("B", guardada.GetProperty("estatus").GetString());
        // Python responde con microsegundos al crear, pero guarda milisegundos.
        Assert.Equal(
            jefatura.GetProperty("fecha_alta").GetDateTimeOffset(),
            guardada.GetProperty("fecha_alta").GetDateTimeOffset(),
            TimeSpan.FromMilliseconds(1));
    }

    [Theory(SkipTestWithoutData = true)]
    [MemberData(nameof(Backend.Todos), MemberType = typeof(Backend))]
    public async Task Rechaza_datos_invalidos_y_referencias_inexistentes(string url)
    {
        using var rh = await Backend.Como(url, Rh);
        var jefatura = (await rh.Enviar("GET", "departamentos-jefes/").Espera(200))[0];
        var (departamento, puesto) = (jefatura.Id("id_departamento"), jefatura.Id("id_puesto"));
        (string Metodo, string Ruta, object Cuerpo, int Estatus, string[] Errores)[] casos =
        [
            ("POST", "departamentos/", new { descripcion = new string('a', 256) }, 422,
                ["body.nombre: Field required", "body.descripcion: String should have at most 255 characters"]),
            ("PATCH", $"departamentos/{IdInexistente}", new { nombre = (string?)null }, 422,
                ["body: Value error, El campo nombre no puede ser nulo"]),
            ("PATCH", $"departamentos/{IdInexistente}", new { nombre = "x" }, 404,
                [$"Departamento con id {IdInexistente} no encontrado"]),
            ("POST", "puestos/", new { nombre = " ", nivel = 0 }, 422,
                [
                    "body.nombre: String should have at least 1 character",
                    "body.nivel: Input should be greater than or equal to 1",
                ]),
            ("POST", "puestos/", new { nombre = "x", nivel = 1001 }, 422,
                ["body.nivel: Input should be less than or equal to 1000"]),
            ("POST", "puestos/", new { nombre = "x", nivel = (int?)null }, 422,
                ["body.nivel: Input should be a valid integer"]),
            ("PATCH", $"puestos/{IdInexistente}", new { nivel = (int?)null }, 422,
                ["body: Value error, El campo nivel no puede ser nulo"]),
            ("PATCH", $"puestos/{IdInexistente}", new { nivel = 2 }, 404,
                [$"Puesto con id {IdInexistente} no encontrado"]),
            ("PATCH", $"oficinas/{IdInexistente}", new { }, 422, ["body.nombre: Field required"]),
            ("PATCH", $"oficinas/{IdInexistente}", new { nombre = "x" }, 404,
                [$"Oficina con id {IdInexistente} no encontrada"]),
            ("POST", "departamentos-jefes/", new { }, 422,
                ["body.id_departamento: Field required", "body.id_puesto: Field required"]),
            ("POST", "departamentos-jefes/", new { id_departamento = IdInexistente, id_puesto = puesto }, 404,
                [$"Departamento con id {IdInexistente} no encontrado"]),
            ("POST", "departamentos-jefes/",
                new { id_departamento = departamento, id_puesto = puesto, id_departamento_responde = IdInexistente },
                404, [$"Departamento con id {IdInexistente} no encontrado"]),
            ("POST", "departamentos-jefes/", new { id_departamento = departamento, id_puesto = IdInexistente }, 404,
                [$"Puesto con id {IdInexistente} no encontrado"]),
            ("POST", "departamentos-jefes/",
                new { id_departamento = departamento, id_puesto = puesto, id_empleado = IdInexistente },
                404, [$"Empleado con id {IdInexistente} no encontrado"]),
        ];

        foreach (var (metodo, ruta, cuerpo, estatus, errores) in casos)
        {
            await rh.Enviar(metodo, ruta, Json(cuerpo)).Rechaza(estatus, errores);
        }

        await rh.Enviar("DELETE", $"departamentos-jefes/{IdInexistente}")
            .Rechaza(404, $"Jefe de departamento con id {IdInexistente} no encontrado");

        // El texto del error de un UUID varía; el frontend solo depende del campo.
        Assert.Equal(["path.id_puesto"], Respuestas.Campos(await rh.Enviar("GET", "puestos/abc").Espera(422)));
        Assert.Equal(
            ["body.id_departamento", "body.id_puesto", "body.id_empleado"],
            Respuestas.Campos(await rh.Enviar(
                    "POST", "departamentos-jefes/", """{"id_departamento":"abc","id_puesto":null,"id_empleado":5}""")
                .Espera(422)));
    }

    [Theory(SkipTestWithoutData = true)]
    [MemberData(nameof(Backend.Todos), MemberType = typeof(Backend))]
    public async Task Exige_sesion_y_permiso_antes_de_validar(string url)
    {
        using var anonimo = Backend.Anonimo(url);
        using var sinPermiso = await Backend.Como(url, SinPermiso);

        foreach (var catalogo in new[] { "departamentos", "puestos", "oficinas", "departamentos-jefes" })
        {
            await anonimo.Enviar("GET", $"{catalogo}/").Rechaza(401, "Not authenticated");
            await RechazaEscritura("POST", $"{catalogo}/");
            await RechazaEscritura("DELETE", $"{catalogo}/{IdInexistente}");
            if (catalogo != "departamentos-jefes")
            {
                await anonimo.Enviar("GET", $"{catalogo}/{IdInexistente}").Rechaza(401, "Not authenticated");
                await RechazaEscritura("PATCH", $"{catalogo}/{IdInexistente}");
            }
        }

        async Task RechazaEscritura(string metodo, string ruta)
        {
            await anonimo.Enviar(metodo, ruta, "{}").Rechaza(401, "Not authenticated");
            await sinPermiso.Enviar(metodo, ruta, "{}").Rechaza(403, "No tienes permiso para realizar esta acción");
        }
    }

    [Theory(SkipTestWithoutData = true)]
    [MemberData(nameof(Backend.Todos), MemberType = typeof(Backend))]
    public async Task Altas_simultaneas_iguales_guardan_una_sola(string url)
    {
        using var rh = await Backend.Como(url, Rh);
        var departamento = await UnaSola("departamentos/", new { nombre = Unico() });
        var puesto = await UnaSola("puestos/", new { nombre = Unico(), nivel = 1 });
        var jefatura = await UnaSola("departamentos-jefes/", new { id_departamento = departamento, id_puesto = puesto });

        await rh.Enviar("DELETE", $"departamentos-jefes/{jefatura}").Espera(204);

        async Task<Guid> UnaSola(string ruta, object datos)
        {
            var respuestas = await Task.WhenAll(
                Enumerable.Range(0, 8).Select(_ => rh.Enviar("POST", ruta, Json(datos))));
            Assert.Equal(
                Enumerable.Repeat(409, 7).Prepend(201), respuestas.Select(r => (int)r.StatusCode).Order());
            return (await Task.FromResult(respuestas.Single(r => (int)r.StatusCode == 201)).Espera(201)).Id();
        }
    }

    private static string Unico() => $"Contrato {Guid.NewGuid():N}";

    private static string Json(object datos) => JsonSerializer.Serialize(datos);

    private static void EsReciente(JsonElement fecha)
    {
        Assert.EndsWith("Z", fecha.GetString());
        Assert.InRange(fecha.GetDateTimeOffset(), DateTimeOffset.UtcNow.AddMinutes(-5), DateTimeOffset.UtcNow.AddMinutes(5));
    }
}
