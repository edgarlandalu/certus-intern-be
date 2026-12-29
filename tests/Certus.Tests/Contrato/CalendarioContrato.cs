using Xunit;

namespace Certus.Tests.Contrato;

[Collection(Backend.Coleccion)]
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

        var fecha = await rh.Enviar(
                "POST", "calendario/", """{"titulo":" Reunión anual ","fecha":"2027-03-10","tipo":"EVENTO_INTERNO"}""")
            .Espera(201);
        var id = fecha.Id();
        Respuestas.Igual(Fecha(id, "Reunión anual", "2027-03-10", "EVENTO_INTERNO", null), fecha);

        var ruta = $"calendario/{id}";
        Respuestas.Igual(
            Fecha(id, "Reunión anual", "2027-03-11", "EVENTO_INTERNO", "Patio"),
            await rh.Enviar("PATCH", ruta, """{"fecha":"2027-03-11","descripcion":"Patio"}""").Espera(200));

        // Solo null vacía la descripción; lo que no se envía se conserva.
        await rh.Enviar("PATCH", ruta, """{"tipo":"DESCANSO_OFICIAL"}""").Espera(200);
        await rh.Enviar("PATCH", ruta, """{"descripcion":null}""").Espera(200);

        Respuestas.Igual(
            new[]
            {
                Fecha(id, "Reunión anual", "2027-03-11", "DESCANSO_OFICIAL", null),
                Fecha(null, "Natalicio de Benito Juárez", "2027-03-15", "DESCANSO_OFICIAL", null),
            },
            await empleado.Enviar("GET", "calendario/?desde=2027-03-11&hasta=2027-03-15").Espera(200));

        await rh.Enviar("DELETE", ruta).Espera(204);
        await rh.Enviar("DELETE", ruta).Espera(404);
    }

    [Theory(SkipTestWithoutData = true)]
    [MemberData(nameof(Backend.Todos), MemberType = typeof(Backend))]
    public async Task Muestra_los_cumpleanos_solo_de_empleados_activos(string url)
    {
        using var rh = await Backend.Como(url, Rh);
        var id = await Backend.IdEmpleado(await Backend.Como(url, "desarrollo"));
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
            (await rh.Enviar("GET", "calendario/?desde=2027-02-27&hasta=2027-03-02").Espera(200))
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
            await rh.Enviar(metodo, ruta, cuerpo).Rechaza(estatus, errores);
        }

        await rh.Enviar("GET", "calendario/?desde=2028-01-01&hasta=2028-12-31").Espera(200);

        // El texto del error de un UUID o una fecha mal escritos varía; el frontend solo depende del campo.
        Assert.Equal(["path.id_fecha"], Respuestas.Campos(await rh.Enviar("DELETE", "calendario/abc").Espera(422)));
        Assert.Equal(
            ["query.desde"],
            Respuestas.Campos(await rh.Enviar("GET", "calendario/?desde=x&hasta=2027-01-01").Espera(422)));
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
            await anonimo.Enviar(metodo, ruta, cuerpo).Rechaza(401, "Not authenticated");
            await tokenFalso.Enviar(metodo, ruta, cuerpo).Rechaza(401, "Token inválido");
        }

        foreach (var (metodo, ruta, cuerpo) in escrituras)
        {
            await empleado.Enviar(metodo, ruta, cuerpo).Rechaza(403, "No tienes permiso para realizar esta acción");
        }
    }

    [Theory(SkipTestWithoutData = true)]
    [MemberData(nameof(Backend.Todos), MemberType = typeof(Backend))]
    public async Task Una_baja_corta_la_sesion_abierta(string url)
    {
        using var rh = await Backend.Como(url, Rh);
        using var empleado = Backend.ConToken(url, await Backend.IniciarSesion(url, "coord.desarrollo"));
        var id = await Backend.IdEmpleado(empleado);

        await rh.Enviar("PATCH", $"empleados/{id}", """{"estatus":"I"}""");
        try
        {
            await empleado.Enviar("GET", "calendario/").Rechaza(401, "El usuario ya no tiene acceso");
            await empleado.Enviar("GET", "calendario/").Rechaza(401, "Token inválido");
        }
        finally
        {
            await rh.Enviar("PATCH", $"empleados/{id}", """{"estatus":"A"}""");
        }
    }

    private static object Fecha(Guid? id, string titulo, string fecha, string tipo, string? descripcion) =>
        new { id, titulo, fecha, tipo, descripcion };
}
