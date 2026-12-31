using System.Text.Json;
using Certus.Api.Shared;
using Xunit;
using static Certus.Tests.Contrato.Respuestas;

namespace Certus.Tests.Contrato;

[Collection(Backend.Coleccion)]
public sealed class HorariosContrato
{
    private const string Rh = "gerente.rh";
    private const string NoExiste = $"Horario con id {IdInexistente} no encontrado";

    private static readonly DateOnly Hoy = TimeProvider.System.Hoy();

    /// <summary>El lunes de la semana siguiente: así un cambio no comparte semana con los días anteriores.</summary>
    private static readonly DateOnly Lunes = Hoy.AddDays(8 - (Hoy.DayOfWeek is DayOfWeek.Sunday ? 7 : (int)Hoy.DayOfWeek));

    [Theory(SkipTestWithoutData = true)]
    [MemberData(nameof(Backend.Todos), MemberType = typeof(Backend))]
    public async Task RH_administra_horarios_que_todos_ven(string url)
    {
        using var rh = await Backend.Como(url, Rh);
        using var empleado = await Backend.Como(url, "soporte");
        var nombre = Unico();
        var creado = await rh.Enviar(
            "POST", "horarios/", Json(new { nombre = $" {nombre} ", desde = Hoy, dias = Dias(1, 5) })).Espera(201);
        var id = creado.Id();
        var original = Version(Hoy, Dias(1, 5), 40);
        Igual(new { id, nombre, activo = true, versiones = new[] { original } }, creado);

        // Los días nuevos no cambian los anteriores; repetir la fecha los reemplaza.
        var ruta = $"horarios/{id}";
        await CambiarDias(rh, id, Lunes, Dias(1, 4)).Espera(200);
        var dias = Dias(6, 7);
        var cambiado = await CambiarDias(rh, id, Lunes, dias).Espera(200);
        var nueva = Version(Lunes, dias, 16, "Trabajar en domingo da derecho a una prima de al menos 25 %");
        Igual(new { id, nombre, activo = true, versiones = new[] { original, nueva } }, cambiado);

        await rh.Enviar("POST", "horarios/", Json(new { nombre = nombre.ToUpperInvariant(), desde = Hoy, dias }))
            .Rechaza(409, $"Ya existe un horario llamado {nombre.ToUpperInvariant()}");
        var otro = (await rh.Enviar("POST", "horarios/", Json(new { nombre = Unico(), desde = Hoy, dias })).Espera(201)).Id();
        await rh.Enviar("PATCH", $"horarios/{otro}", Json(new { nombre })).Rechaza(409, $"Ya existe un horario llamado {nombre}");

        nombre = Unico();
        await rh.Enviar("PATCH", ruta, Json(new { nombre })).Espera(200);
        var editado = await rh.Enviar("PATCH", ruta, """{"activo":false}""").Espera(200);
        Igual(new { id, nombre, activo = false, versiones = new[] { original, nueva } }, editado);
        Igual(editado, (await Lista(empleado, "horarios/")).Single(h => h.Id() == id));
    }

    [Theory(SkipTestWithoutData = true)]
    [MemberData(nameof(Backend.Todos), MemberType = typeof(Backend))]
    public async Task La_revision_lista_los_horarios_que_exceden_el_maximo_de_un_anio(string url)
    {
        using var rh = await Backend.Como(url, Rh);
        var nombre = Unico();
        var permitido = await Crear(rh, Dias(1, 5));
        var id = (await rh.Enviar(
            "POST", "horarios/", Json(new { nombre, desde = Hoy, dias = Dias(1, 5, salida: "16:31") })).Espera(201)).Id();

        var exceden = await Lista(rh, "horarios/revision?anio=2030");

        Igual(
            new { id, nombre, activo = true, horas_semana = 40.08, maximo_semanal = 40 }, exceden.Single(h => h.Id() == id));
        Assert.DoesNotContain(permitido, exceden.Select(h => h.Id()));
        Assert.DoesNotContain(id, (await Lista(rh, "horarios/revision?anio=2025")).Select(h => h.Id()));
    }

    [Theory(SkipTestWithoutData = true)]
    [MemberData(nameof(Backend.Todos), MemberType = typeof(Backend))]
    public async Task Rechaza_horarios_invalidos(string url)
    {
        using var rh = await Backend.Como(url, Rh);
        var id = await Crear(rh, Dias(1, 5));
        var ruta = $"horarios/{id}";

        await Campo("POST", "horarios/", "{}", "body.nombre", "body.desde", "body.dias");
        await Campo("POST", "horarios/", """{"nombre":" ","desde":"ayer","dias":[],"x":1}""",
            "body.nombre", "body.desde", "body.dias", "body.x");
        await Campo("POST", "horarios/", Json(new { nombre = "x", desde = Hoy, dias = 1 }), "body.dias");
        await Campo("POST", "horarios/", Json(new { nombre = "x", desde = Hoy, dias = Dias(1, 7).Append(Dias(1, 1)[0]) }),
            "body.dias");
        await Campo(
            "PUT",
            $"{ruta}/dias/{Lunes:yyyy-MM-dd}",
            """
            {"dias":[
                {"dia":1,"entrada":"08:00","salida":"16:30","minutos_descanso":30,"descanso_cuenta":false},
                7,
                {"dia":8,"entrada":"8:00","salida":"24:00","minutos_descanso":-1,"descanso_cuenta":"no","x":1},
                {}
            ]}
            """,
            "body.dias.1",
            "body.dias.2.dia",
            "body.dias.2.entrada",
            "body.dias.2.salida",
            "body.dias.2.minutos_descanso",
            "body.dias.2.descanso_cuenta",
            "body.dias.2.x",
            "body.dias.3.dia",
            "body.dias.3.entrada",
            "body.dias.3.salida",
            "body.dias.3.minutos_descanso",
            "body.dias.3.descanso_cuenta");
        await CambiarDias(rh, id, Lunes, [.. Dias(1, 2), .. Dias(1, 1)])
            .Rechaza(422, "body: Value error, Un día no puede repetirse");
        await Campo("PUT", "horarios/abc/dias/ayer", Json(new { dias = Dias(1, 5) }), "path.id_horario", "path.desde");
        await Campo("PATCH", ruta, "{}", "body");
        await Campo("PATCH", ruta, """{"nombre":null}""", "body");
        await Campo("PATCH", ruta, """{"dias":[]}""", "body.dias");
        await Campo("GET", "horarios/revision", null, "query.anio");
        await Campo("GET", "horarios/revision?anio=99999", null, "query.anio");

        await CambiarDias(rh, id, Lunes, Dias(1, 7)).Espera(422);
        await CambiarDias(rh, id, Lunes, Dias(1, 6)).Espera(422); // 48 horas.
        await CambiarDias(rh, id, DateOnly.MaxValue, Dias(1, 5)).Espera(422);
        await CambiarDias(rh, id, Hoy.AddDays(-1), Dias(1, 5))
            .Rechaza(422, "Los días de un horario solo cambian desde hoy o después");
        await CambiarDias(rh, Guid.Empty, Lunes, Dias(1, 5)).Rechaza(404, NoExiste);
        await rh.Enviar("PATCH", $"horarios/{IdInexistente}", """{"activo":true}""").Rechaza(404, NoExiste);

        async Task Campo(string metodo, string destino, string? cuerpo, params string[] campos) =>
            Assert.Equal(campos, Campos(await rh.Enviar(metodo, destino, cuerpo).Espera(422)));
    }

    /// <summary>Sin el bloqueo, las dos insertarían los mismos días o quedarían mezclados.</summary>
    [Theory(SkipTestWithoutData = true)]
    [MemberData(nameof(Backend.Todos), MemberType = typeof(Backend))]
    public async Task Dos_cambios_simultaneos_de_los_mismos_dias_no_se_mezclan(string url)
    {
        using var rh = await Backend.Como(url, Rh);
        var id = await Crear(rh, Dias(1, 5));

        await Task.WhenAll(Enumerable.Range(0, 8).Select(
            i => CambiarDias(rh, id, Lunes, i % 2 == 0 ? Dias(1, 3) : Dias(4, 5)).Espera(200)));

        var version = (await Lista(rh, "horarios/")).Single(h => h.Id() == id).GetProperty("versiones")[1];
        Assert.Contains(version.GetProperty("horas_semana").GetDecimal(), new[] { 24m, 16m });
    }

    [Theory(SkipTestWithoutData = true)]
    [MemberData(nameof(Backend.Todos), MemberType = typeof(Backend))]
    public async Task Exige_sesion_y_permiso_antes_de_validar(string url)
    {
        using var anonimo = Backend.Anonimo(url);
        using var empleado = await Backend.Como(url, "soporte");
        (string Metodo, string Ruta, string? Cuerpo)[] reservadas =
        [
            ("POST", "horarios/", "{}"),
            ("PATCH", "horarios/abc", "{}"),
            ("PUT", "horarios/abc/dias/ayer", "{}"),
            ("GET", "horarios/revision", null),
        ];

        foreach (var (metodo, ruta, cuerpo) in reservadas.Prepend(("GET", "horarios/", null)))
        {
            await anonimo.Enviar(metodo, ruta, cuerpo).Rechaza(401, "Not authenticated");
        }

        foreach (var (metodo, ruta, cuerpo) in reservadas)
        {
            await empleado.Enviar(metodo, ruta, cuerpo).Rechaza(403, "No tienes permiso para realizar esta acción");
        }
    }

    private static async Task<Guid> Crear(HttpClient rh, object[] dias) =>
        (await rh.Enviar("POST", "horarios/", Json(new { nombre = Unico(), desde = Hoy, dias })).Espera(201)).Id();

    private static Task<HttpResponseMessage> CambiarDias(HttpClient rh, Guid id, DateOnly desde, object[] dias) =>
        rh.Enviar("PUT", $"horarios/{id}/dias/{desde:yyyy-MM-dd}", Json(new { dias }));

    private static async Task<JsonElement[]> Lista(HttpClient cliente, string ruta) =>
        [.. (await cliente.Enviar("GET", ruta).Espera(200)).EnumerateArray()];

    private static object Version(DateOnly desde, object[] dias, decimal horas, params string[] avisos) =>
        new { desde, dias, horas_semana = horas, avisos };

    /// <summary>De 8:00 a 16:30 con media hora de descanso: 8 horas.</summary>
    private static object[] Dias(int primero, int ultimo, string salida = "16:30") =>
        [.. Enumerable.Range(primero, ultimo - primero + 1).Select(
            dia => new { dia, entrada = "08:00", salida, minutos_descanso = 30, descanso_cuenta = false })];
}
