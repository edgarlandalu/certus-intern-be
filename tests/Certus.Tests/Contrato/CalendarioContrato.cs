using System.Text.Json;
using Xunit;

namespace Certus.Tests.Contrato;

public sealed class CalendarioContrato
{
    private const string Rh = "gerente.rh";
    private const string Empleado = "soporte";
    private const string Inexistente = "calendario/00000000-0000-0000-0000-000000000000";

    [Theory(SkipTestWithoutData = true)]
    [MemberData(nameof(Backend.Todos), MemberType = typeof(Backend))]
    public async Task RH_crea_edita_y_borra_una_fecha_que_todos_ven(string url)
    {
        using var rh = await Backend.Como(url, Rh);
        using var empleado = await Backend.Como(url, Empleado);

        var creada = await rh.Enviar(
            "POST", "calendario/", """{"titulo":" Reunión anual ","fecha":"2027-03-10","tipo":"EVENTO_INTERNO"}""");
        Assert.Equal(201, (int)creada.StatusCode);
        var fecha = await Backend.Json(creada);
        var id = fecha.GetProperty("id").GetGuid();
        Igual(Fecha(id, "Reunión anual", "2027-03-10", "EVENTO_INTERNO", null), fecha);

        var ruta = $"calendario/{id}";
        var editada = await rh.Enviar("PATCH", ruta, """{"fecha":"2027-03-11","descripcion":"Patio"}""");
        Assert.Equal(200, (int)editada.StatusCode);
        Igual(Fecha(id, "Reunión anual", "2027-03-11", "EVENTO_INTERNO", "Patio"), await Backend.Json(editada));

        // Solo null vacía la descripción; lo que no se envía se conserva.
        await rh.Enviar("PATCH", ruta, """{"tipo":"DESCANSO_OFICIAL"}""");
        await rh.Enviar("PATCH", ruta, """{"descripcion":null}""");

        Igual(
            $"[{Fecha(id, "Reunión anual", "2027-03-11", "DESCANSO_OFICIAL", null)},"
            + $"{Fecha(null, "Natalicio de Benito Juárez", "2027-03-15", "DESCANSO_OFICIAL", null)}]",
            await Backend.Json(await empleado.Enviar("GET", "calendario/?desde=2027-03-11&hasta=2027-03-15")));

        Assert.Equal(204, (int)(await rh.Enviar("DELETE", ruta)).StatusCode);
        Assert.Equal(404, (int)(await rh.Enviar("DELETE", ruta)).StatusCode);
    }

    [Theory(SkipTestWithoutData = true)]
    [MemberData(nameof(Backend.Todos), MemberType = typeof(Backend))]
    public async Task Muestra_los_cumpleanos_solo_de_empleados_activos(string url)
    {
        using var rh = await Backend.Como(url, Rh);
        var id = await IdEmpleado(await Backend.Como(url, "desarrollo"));
        await rh.Enviar("PATCH", $"empleados/{id}", """{"fecha_nacimiento":"2000-02-29"}""");

        Assert.Equal("2027-02-28", await FechaDeCumpleanos());

        await rh.Enviar("PATCH", $"empleados/{id}", """{"estatus":"I"}""");
        try
        {
            Assert.Null(await FechaDeCumpleanos());
        }
        finally
        {
            await rh.Enviar("PATCH", $"empleados/{id}", """{"estatus":"A"}""");
        }

        async Task<string?> FechaDeCumpleanos() =>
            (await Backend.Json(await rh.Enviar("GET", "calendario/?desde=2027-02-27&hasta=2027-03-02")))
            .EnumerateArray()
            .Where(f => f.GetProperty("tipo").GetString() == "CUMPLEANOS")
            .Select(f => f.GetProperty("fecha").GetString())
            .SingleOrDefault();
    }

    [Theory(SkipTestWithoutData = true)]
    [MemberData(nameof(Backend.Todos), MemberType = typeof(Backend))]
    public async Task Rechaza_los_datos_invalidos_con_el_mismo_error(string url)
    {
        using var rh = await Backend.Como(url, Rh);
        const string Opciones = "Input should be 'DESCANSO_OFICIAL', 'EVENTO_INTERNO' or 'CUMPLEANOS'";
        (string Metodo, string Ruta, string? Cuerpo, int Estatus, string[] Errores)[] casos =
        [
            ("GET", "calendario/", null, 422, ["query.desde: Field required", "query.hasta: Field required"]),
            ("GET", "calendario/?desde=2027-01-02&hasta=2027-01-01", null, 422,
                ["La fecha final no puede ser anterior a la inicial"]),
            ("GET", "calendario/?desde=2026-01-01&hasta=2027-01-02", null, 422, ["El rango máximo es de 366 días"]),
            ("GET", "calendario/?desde=2028-01-01&hasta=2028-12-31", null, 200, []),
            ("POST", "calendario/", "{}", 422,
                ["body.titulo: Field required", "body.fecha: Field required", "body.tipo: Field required"]),
            ("POST", "calendario/", """{"titulo":"  ","fecha":null,"tipo":"OTRO","descripcion":5}""", 422,
                [
                    "body.titulo: String should have at least 1 character",
                    "body.fecha: Input should be a valid date",
                    $"body.tipo: {Opciones}",
                    "body.descripcion: Input should be a valid string",
                ]),
            ("POST", "calendario/",
                $$"""{"titulo":"{{new string('a', 101)}}","fecha":"2027-01-01","tipo":"EVENTO_INTERNO"}""", 422,
                ["body.titulo: String should have at most 100 characters"]),
            ("POST", "calendario/", """{"titulo":"Ana","fecha":"2027-01-01","tipo":"CUMPLEANOS"}""", 422,
                ["Los cumpleaños se toman de la fecha de nacimiento del empleado"]),
            ("POST", "calendario/", "{malo", 422, ["body.1: JSON decode error"]),
            ("POST", "calendario/", "[]", 422,
                ["body: Input should be a valid dictionary or object to extract fields from"]),
            ("PATCH", Inexistente, "{}", 422,
                ["body: Value error, Debe proporcionar al menos un campo para actualizar"]),
            ("PATCH", Inexistente, """{"titulo":null}""", 422,
                ["body: Value error, El campo titulo no puede ser nulo"]),
            ("PATCH", Inexistente, """{"titulo":"x"}""", 404,
                ["Fecha de calendario con id 00000000-0000-0000-0000-000000000000 no encontrada"]),
        ];

        foreach (var (metodo, ruta, cuerpo, estatus, errores) in casos)
        {
            var respuesta = await rh.Enviar(metodo, ruta, cuerpo);

            Assert.True(estatus == (int)respuesta.StatusCode, $"{metodo} {ruta} {cuerpo}: {respuesta.StatusCode}");
            if (estatus != 200)
            {
                Assert.Equal(errores, Errores(await Backend.Json(respuesta)));
            }
        }

        // El texto del error de un UUID o una fecha mal escritos varía; el frontend solo depende del campo.
        Assert.Equal(["path.id_fecha"], Campos(await Backend.Json(await rh.Enviar("DELETE", "calendario/abc"))));
        Assert.Equal(
            ["query.desde"],
            Campos(await Backend.Json(await rh.Enviar("GET", "calendario/?desde=x&hasta=2027-01-01"))));
    }

    [Theory(SkipTestWithoutData = true)]
    [MemberData(nameof(Backend.Todos), MemberType = typeof(Backend))]
    public async Task Exige_sesion_y_permiso_antes_de_validar(string url)
    {
        using var anonimo = Backend.Anonimo(url);
        using var tokenFalso = Backend.ConToken(url, "falso");
        using var empleado = await Backend.Como(url, Empleado);
        (string Metodo, string Ruta, string? Cuerpo)[] escrituras =
            [("POST", "calendario/", "{}"), ("PATCH", Inexistente, "{}"), ("DELETE", Inexistente, null)];

        foreach (var (metodo, ruta, cuerpo) in escrituras.Prepend(("GET", "calendario/", null)))
        {
            await Rechaza(anonimo, metodo, ruta, cuerpo, 401, "Not authenticated");
            await Rechaza(tokenFalso, metodo, ruta, cuerpo, 401, "Token inválido");
        }

        foreach (var (metodo, ruta, cuerpo) in escrituras)
        {
            await Rechaza(empleado, metodo, ruta, cuerpo, 403, "No tienes permiso para realizar esta acción");
        }
    }

    [Theory(SkipTestWithoutData = true)]
    [MemberData(nameof(Backend.Todos), MemberType = typeof(Backend))]
    public async Task Una_baja_corta_la_sesion_abierta(string url)
    {
        using var rh = await Backend.Como(url, Rh);
        using var empleado = Backend.ConToken(url, await Backend.IniciarSesion(url, "coord.desarrollo"));
        var id = await IdEmpleado(empleado);

        await rh.Enviar("PATCH", $"empleados/{id}", """{"estatus":"I"}""");
        try
        {
            await Rechaza(empleado, "GET", "calendario/", null, 401, "El usuario ya no tiene acceso");
            await Rechaza(empleado, "GET", "calendario/", null, 401, "Token inválido");
        }
        finally
        {
            await rh.Enviar("PATCH", $"empleados/{id}", """{"estatus":"A"}""");
        }
    }

    private static async Task Rechaza(
        HttpClient cliente, string metodo, string ruta, string? cuerpo, int estatus, string mensaje)
    {
        var respuesta = await cliente.Enviar(metodo, ruta, cuerpo);
        Assert.Equal(estatus, (int)respuesta.StatusCode);
        Assert.Equal([mensaje], Errores(await Backend.Json(respuesta)));
    }

    private static async Task<Guid> IdEmpleado(HttpClient cliente) =>
        (await Backend.Json(await cliente.Enviar("GET", "roles/me"))).GetProperty("id_empleado").GetGuid();

    private static string Fecha(Guid? id, string titulo, string fecha, string tipo, string? descripcion) =>
        JsonSerializer.Serialize(new { id, titulo, fecha, tipo, descripcion });

    private static void Igual(string esperado, JsonElement recibido) =>
        Assert.True(
            JsonElement.DeepEquals(JsonDocument.Parse(esperado).RootElement, recibido),
            $"Esperado: {esperado}\nRecibido: {recibido}");

    /// <summary>`detail` es un texto o una lista con `loc` y `msg`.</summary>
    private static string[] Errores(JsonElement cuerpo)
    {
        var detalle = cuerpo.GetProperty("detail");
        return detalle.ValueKind == JsonValueKind.String
            ? [detalle.GetString()!]
            : [.. detalle.EnumerateArray().Select(e => $"{Loc(e)}: {e.GetProperty("msg").GetString()}")];
    }

    private static string[] Campos(JsonElement cuerpo) =>
        [.. cuerpo.GetProperty("detail").EnumerateArray().Select(Loc)];

    private static string Loc(JsonElement error) => string.Join('.', error.GetProperty("loc").EnumerateArray());
}
