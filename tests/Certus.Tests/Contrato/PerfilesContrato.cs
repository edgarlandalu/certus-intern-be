using System.Text.Json;
using Xunit;
using static Certus.Tests.Contrato.Respuestas;

namespace Certus.Tests.Contrato;

[Collection(Backend.Coleccion)]
public sealed class PerfilesContrato
{
    private const string Rh = "gerente.rh";
    private const string SinPermiso = "coord.soporte";
    private const string NombreRepetido = "El nombre del perfil ya está registrado";
    private const string ReferenciaInexistente = "El departamento, puesto u oficina indicado no existe";

    [Theory(SkipTestWithoutData = true)]
    [MemberData(nameof(Backend.Todos), MemberType = typeof(Backend))]
    public async Task RH_administra_perfiles_que_todos_ven(string url)
    {
        using var rh = await Backend.Como(url, Rh);
        using var lector = await Backend.Como(url, SinPermiso);
        var nombre = Unico();
        var oficina = (await rh.Enviar("POST", "oficinas/", Json(new { nombre })).Espera(201)).Id();

        var creado = await rh.Enviar("POST", "perfiles/", Json(new { nombre = $" {nombre} ", estatus = " A " })).Espera(201);
        var ruta = $"perfiles/{creado.Id()}";
        EsReciente(creado.GetProperty("fecha"));
        EsPerfil(creado, nombre, null, "A");
        Assert.Equal(JsonValueKind.Null, creado.GetProperty("actualizacion").ValueKind);

        var editado = await rh.Enviar("PATCH", ruta, Json(new { id_oficina = oficina })).Espera(200);
        EsReciente(editado.GetProperty("actualizacion"));
        EsPerfil(editado, nombre, oficina, "A");

        // Conservar el nombre propio, aun con otras mayúsculas, no es repetirlo.
        nombre = nombre.ToUpperInvariant();
        await rh.Enviar("PATCH", ruta, Json(new { nombre, estatus = (string?)null })).Espera(200);
        var guardado = await lector.Enviar("GET", ruta).Espera(200);
        EsPerfil(guardado, nombre, oficina, null);
        EsReciente(guardado.GetProperty("fecha"));
        Assert.Contains(
            (await lector.Enviar("GET", "perfiles/").Espera(200)).EnumerateArray(),
            perfil => JsonElement.DeepEquals(guardado, perfil));

        await rh.Enviar("DELETE", $"oficinas/{oficina}").Rechaza(
            409, "La oficina está en uso por empleados, perfiles o jefaturas; quítalo de ahí primero");
        await rh.Enviar("PATCH", ruta, """{"id_oficina":null}""").Espera(200);
        await rh.Enviar("DELETE", $"oficinas/{oficina}").Espera(204);

        await rh.Enviar("DELETE", ruta).Espera(204);
        await rh.Enviar("DELETE", ruta).Rechaza(404, $"Perfil con id {creado.Id()} no encontrado");
        await lector.Enviar("GET", ruta).Rechaza(404, $"Perfil con id {creado.Id()} no encontrado");

        void EsPerfil(JsonElement perfil, string nombreEsperado, Guid? idOficina, string? estatus) => Igual(
            new
            {
                id = creado.Id(),
                nombre = nombreEsperado,
                id_departamento = (Guid?)null,
                id_puesto = (Guid?)null,
                id_oficina = idOficina,
                estatus,
                fecha = perfil.GetProperty("fecha"),
                actualizacion = perfil.GetProperty("actualizacion"),
            },
            perfil);
    }

    [Theory(SkipTestWithoutData = true)]
    [MemberData(nameof(Backend.Todos), MemberType = typeof(Backend))]
    public async Task Un_perfil_en_uso_no_se_borra(string url)
    {
        using var rh = await Backend.Como(url, Rh);
        var empleado = $"empleados/{await Backend.IdEmpleado(await Backend.Como(url, "desarrollo"))}";
        var perfil = (await rh.Enviar("POST", "perfiles/", Json(new { nombre = Unico() })).Espera(201)).Id();
        await rh.Enviar("PATCH", empleado, Json(new { id_perfil = perfil })).Espera(200);

        await rh.Enviar("DELETE", $"perfiles/{perfil}")
            .Rechaza(409, "El perfil está en uso por empleados; quítalo de ahí primero");
        await rh.Enviar("GET", $"perfiles/{perfil}").Espera(200);

        await rh.Enviar("PATCH", empleado, """{"id_perfil":null}""").Espera(200);
        await rh.Enviar("DELETE", $"perfiles/{perfil}").Espera(204);
    }

    [Theory(SkipTestWithoutData = true)]
    [MemberData(nameof(Backend.Todos), MemberType = typeof(Backend))]
    public async Task Rechaza_nombres_repetidos_referencias_inexistentes_y_datos_invalidos(string url)
    {
        using var rh = await Backend.Como(url, Rh);
        var (nombre, otro) = (Unico(), Unico());
        var primero = $"perfiles/{(await rh.Enviar("POST", "perfiles/", Json(new { nombre })).Espera(201)).Id()}";
        var segundo = $"perfiles/{(await rh.Enviar("POST", "perfiles/", Json(new { nombre = otro })).Espera(201)).Id()}";

        // Si coinciden los dos errores, se informa el nombre repetido.
        await rh.Enviar("POST", "perfiles/", Json(new { nombre = nombre.ToUpperInvariant(), id_puesto = IdInexistente }))
            .Rechaza(409, NombreRepetido);
        await rh.Enviar("PATCH", segundo, Json(new { nombre, id_puesto = IdInexistente })).Rechaza(409, NombreRepetido);
        foreach (var campo in new[] { "id_departamento", "id_puesto", "id_oficina" })
        {
            var referencia = new Dictionary<string, string> { [campo] = IdInexistente };
            await rh.Enviar("PATCH", segundo, Json(referencia)).Rechaza(422, ReferenciaInexistente);
            referencia["nombre"] = Unico();
            await rh.Enviar("POST", "perfiles/", Json(referencia)).Rechaza(422, ReferenciaInexistente);
        }

        await rh.Enviar("POST", "perfiles/", """{"estatus":"AB"}""").Rechaza(
            422, "body.nombre: Field required", "body.estatus: String should have at most 1 character");
        await rh.Enviar("POST", "perfiles/", """{"nombre":"  "}""")
            .Rechaza(422, "body.nombre: String should have at least 1 character");
        await rh.Enviar("POST", "perfiles/", Json(new { nombre = new string('a', 101) }))
            .Rechaza(422, "body.nombre: String should have at most 100 characters");
        await rh.Enviar("PATCH", segundo, """{"nombre":null}""")
            .Rechaza(422, "body: Value error, El campo nombre no puede ser nulo");
        await rh.Enviar("PATCH", segundo, """{"fecha":null}""")
            .Rechaza(422, "body: Value error, Debe proporcionar al menos un campo para actualizar");
        await rh.Enviar("PATCH", $"perfiles/{IdInexistente}", Json(new { nombre }))
            .Rechaza(404, $"Perfil con id {IdInexistente} no encontrado");
        // El texto del error de un UUID varía; el frontend solo depende del campo.
        Assert.Equal(["path.perfil_id"], Campos(await rh.Enviar("GET", "perfiles/abc").Espera(422)));
        Assert.Equal(
            ["body.id_departamento", "body.id_puesto", "body.id_oficina"],
            Campos(await rh.Enviar(
                    "PATCH", segundo, """{"id_departamento":"abc","id_puesto":5,"id_oficina":""}""")
                .Espera(422)));

        await rh.Enviar("DELETE", primero).Espera(204);
        await rh.Enviar("DELETE", segundo).Espera(204);
    }

    [Theory(SkipTestWithoutData = true)]
    [MemberData(nameof(Backend.Todos), MemberType = typeof(Backend))]
    public async Task Exige_sesion_y_permiso_antes_de_validar(string url)
    {
        using var anonimo = Backend.Anonimo(url);
        using var sinPermiso = await Backend.Como(url, SinPermiso);
        const string Ruta = $"perfiles/{IdInexistente}";

        await anonimo.Enviar("GET", "perfiles/").Rechaza(401, "Not authenticated");
        await anonimo.Enviar("GET", Ruta).Rechaza(401, "Not authenticated");
        foreach (var (metodo, ruta) in new[] { ("POST", "perfiles/"), ("PATCH", Ruta), ("DELETE", Ruta) })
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
        var datos = Json(new { nombre = Unico() });

        var respuestas = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => rh.Enviar("POST", "perfiles/", datos)));

        Assert.Equal(Enumerable.Repeat(409, 7).Prepend(201), respuestas.Select(r => (int)r.StatusCode).Order());
        var creado = await Task.FromResult(respuestas.Single(r => (int)r.StatusCode == 201)).Espera(201);
        await rh.Enviar("DELETE", $"perfiles/{creado.Id()}").Espera(204);
    }
}
