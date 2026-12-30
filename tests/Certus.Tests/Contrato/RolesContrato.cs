using System.Text.Json;
using Xunit;
using static Certus.Tests.Contrato.Cuentas;
using static Certus.Tests.Contrato.Respuestas;

namespace Certus.Tests.Contrato;

[Collection(Backend.Coleccion)]
public sealed class RolesContrato
{
    private const string Rh = "gerente.rh";
    private const string OtraRh = "rh";
    private const string SinPermiso = "No tienes permiso para realizar esta acción";
    private const string Original = "Los roles originales no se pueden renombrar ni borrar";
    private const string UltimoRh =
        "Es la última persona de RH con acceso; da ese rol y acceso a otra antes de continuar";

    private static readonly string[] Todos =
    [
        "accesos.administrar", "calendario.borrar", "calendario.crear", "calendario.editar", "catalogos.borrar",
        "catalogos.crear", "catalogos.editar", "catalogos.ver", "empleados.borrar", "empleados.crear",
        "empleados.editar", "jefes.crear", "jefes.dar_de_baja", "jefes.ver", "roles.administrar",
        "usuarios.borrar", "usuarios.crear", "usuarios.editar", "usuarios.ver", "vacaciones.administrar_motivos",
        "vacaciones.ajustar_saldo", "vacaciones.aprobar", "vacaciones.cancelar_aprobadas", "vacaciones.ver_todas",
    ];

    [Theory(SkipTestWithoutData = true)]
    [MemberData(nameof(Backend.Todos), MemberType = typeof(Backend))]
    public async Task Ciclo_de_vida_de_un_rol(string url)
    {
        using var rh = await Backend.Como(url, Rh);
        var nombre = Unico();
        var creado = await rh.Enviar("POST", "roles/", Json(new { nombre = $"  {nombre} ", rol = "COORDINADOR" }))
            .Espera(201);
        var id = creado.Id("id_rol");
        var ruta = $"roles/{id}";
        Igual(DeRol(id, nombre, "COORDINADOR", false, "vacaciones.aprobar"), creado);
        await rh.Enviar("POST", "roles/", Json(new { nombre = nombre.ToUpperInvariant(), rol = "EMPLEADO" }))
            .Rechaza(409, Repetido(nombre.ToUpperInvariant()));

        // La lista enviada sustituye a la anterior, y renombrar conserva los permisos.
        var editado = await rh.Enviar(
            "PUT", $"{ruta}/permisos", """{"permisos":["vacaciones.aprobar","usuarios.ver","usuarios.ver"]}""").Espera(200);
        Igual(DeRol(id, nombre, "COORDINADOR", false, "usuarios.ver", "vacaciones.aprobar"), editado);
        nombre = nombre.ToUpperInvariant(); // Cambiar solo las mayúsculas no es repetirlo.
        var renombrado = await rh.Enviar("PATCH", ruta, Json(new { nombre })).Espera(200);
        Igual(DeRol(id, nombre, "COORDINADOR", false, "usuarios.ver", "vacaciones.aprobar"), renombrado);
        Igual(renombrado, (await Lista(rh, "roles/permisos")).Single(r => r.Id("id_rol") == id));
        Igual(new { id, nombre, rol = "COORDINADOR", es_original = false }, (await Lista(rh, "roles/")).Single(r => r.Id() == id));
        await rh.Enviar("PATCH", ruta, """{"nombre":"gerente"}""").Rechaza(409, Repetido("gerente"));

        var empleado = (await rh.Enviar("POST", "empleados/", "{}").Espera(201)).Id();
        var asignacion = $"roles/empleados/{empleado}";
        await rh.Enviar("GET", asignacion).Rechaza(404, $"El empleado {empleado} no tiene rol asignado");
        var asignado = await rh.Enviar("PUT", asignacion, Json(new { id_rol = id })).Espera(200);
        Igual(new { id_empleado = empleado, id_rol = id, nombre, rol = "COORDINADOR" }, asignado);
        Igual(asignado, await rh.Enviar("GET", asignacion).Espera(200));
        await rh.Enviar("DELETE", ruta).Rechaza(
            409, "El rol está asignado a algún empleado; cámbiaselo antes de borrarlo");

        // Asignar otro lo reemplaza: cada empleado tiene uno solo.
        await rh.Enviar("PUT", asignacion, Json(new { id_rol = await IdRol(rh, "EMPLEADO") })).Espera(200);
        await rh.Enviar("DELETE", ruta).Espera(204);
        await rh.Enviar("DELETE", asignacion).Espera(204);
        await rh.Enviar("DELETE", asignacion).Rechaza(404, $"El empleado {empleado} no tiene rol asignado");

        // Dado de baja ya no existe para nadie, pero su nombre queda reservado.
        Assert.DoesNotContain(await Lista(rh, "roles/"), r => r.Id() == id);
        Assert.DoesNotContain(await Lista(rh, "roles/permisos"), r => r.Id("id_rol") == id);
        var noExiste = $"Rol con id {id} no encontrado";
        await rh.Enviar("DELETE", ruta).Rechaza(404, noExiste);
        await rh.Enviar("PATCH", ruta, """{"nombre":"x"}""").Rechaza(404, noExiste);
        await rh.Enviar("PUT", $"{ruta}/permisos", """{"permisos":[]}""").Rechaza(404, noExiste);
        await rh.Enviar("PUT", asignacion, Json(new { id_rol = id })).Rechaza(404, noExiste);
        await rh.Enviar("POST", "roles/", Json(new { nombre, rol = "EMPLEADO" })).Rechaza(409, Repetido(nombre));
        await rh.Enviar("DELETE", $"empleados/{empleado}").Espera(204);
        await rh.Enviar("PUT", asignacion, Json(new { id_rol = await IdRol(rh, "EMPLEADO") }))
            .Rechaza(404, $"Empleado con id {empleado} no encontrado");
    }

    [Theory(SkipTestWithoutData = true)]
    [MemberData(nameof(Backend.Todos), MemberType = typeof(Backend))]
    public async Task Los_permisos_se_aplican_desde_la_siguiente_peticion(string url)
    {
        using var rh = await Backend.Como(url, Rh);
        var cuenta = await CrearCuenta(rh);
        using var persona = await Entrar(url, cuenta);
        var asignacion = $"roles/empleados/{cuenta.IdEmpleado}";

        // Sin rol entra, pero no consulta nada que dependa de él.
        Igual(MiRol(null, null, null), await persona.Enviar("GET", "roles/me").Espera(200));
        await persona.Enviar("GET", asignacion).Rechaza(403, "El empleado no tiene un rol asignado");

        var nombre = Unico();
        var id = (await rh.Enviar("POST", "roles/", Json(new { nombre, rol = "EMPLEADO", permisos = new[] { "usuarios.ver" } }))
            .Espera(201)).Id("id_rol");
        await rh.Enviar("PUT", asignacion, Json(new { id_rol = id })).Espera(200);
        Igual(MiRol(id, nombre, "EMPLEADO", "usuarios.ver"), await persona.Enviar("GET", "roles/me").Espera(200));
        await persona.Enviar("GET", asignacion).Espera(200); // El propio no exige permiso.
        await persona.Enviar("GET", "usuarios/").Espera(200);

        await rh.Enviar("PUT", $"roles/{id}/permisos", """{"permisos":[]}""").Espera(200);
        Igual(MiRol(id, nombre, "EMPLEADO"), await persona.Enviar("GET", "roles/me").Espera(200));
        await persona.Enviar("GET", "usuarios/").Rechaza(403, SinPermiso);

        await Borrar(rh, cuenta);
        await rh.Enviar("DELETE", $"roles/{id}").Espera(204);

        object MiRol(Guid? id_rol, string? nombre, string? rol, params string[] permisos) =>
            new { id_empleado = cuenta.IdEmpleado, id_rol, nombre, rol, permisos };
    }

    [Theory(SkipTestWithoutData = true)]
    [MemberData(nameof(Backend.Todos), MemberType = typeof(Backend))]
    public async Task Los_originales_no_cambian_de_nombre_ni_de_permisos_fijos(string url)
    {
        using var rh = await Backend.Como(url, Rh);
        var antes = await rh.Enviar("GET", "roles/permisos").Espera(200);
        var originales = antes.EnumerateArray().Where(r => r.GetProperty("es_original").GetBoolean())
            .ToDictionary(r => r.GetProperty("rol").GetString()!);
        Assert.Equal(["COORDINADOR", "EMPLEADO", "GERENCIA_GENERAL", "GERENTE", "RH"], originales.Keys.Order());
        Assert.Equal(Todos, Permisos("RH"));
        Assert.Empty(Permisos("EMPLEADO"));
        foreach (var rol in new[] { "COORDINADOR", "GERENCIA_GENERAL", "GERENTE" })
        {
            Assert.Equal(["vacaciones.aprobar"], Permisos(rol));
        }

        foreach (var rol in originales.Values)
        {
            await rh.Enviar("PATCH", $"roles/{rol.Id("id_rol")}", """{"nombre":"Otro"}""").Rechaza(409, Original);
            await rh.Enviar("DELETE", $"roles/{rol.Id("id_rol")}").Rechaza(409, Original);
        }

        foreach (var (rol, permisos, alterados) in new (string, string[], string)[]
        {
            ("RH", [.. Todos.Except(["roles.administrar", "jefes.crear"])], "jefes.crear, roles.administrar"),
            ("GERENTE", ["vacaciones.aprobar", "accesos.administrar"], "accesos.administrar"),
            ("GERENTE", [], "vacaciones.aprobar"),
            ("COORDINADOR", ["vacaciones.aprobar", "jefes.dar_de_baja"], "jefes.dar_de_baja"),
            ("COORDINADOR", ["usuarios.borrar", "usuarios.editar"], "usuarios.borrar, usuarios.editar, vacaciones.aprobar"),
            ("EMPLEADO", ["vacaciones.aprobar"], "vacaciones.aprobar"),
        })
        {
            var mensaje = $"No se pueden dar ni quitar a un rol de tipo {rol}: {alterados}";
            await rh.Enviar("PUT", $"roles/{originales[rol].Id("id_rol")}/permisos", Json(new { permisos }))
                .Rechaza(422, mensaje);
            if (rol != "RH")
            {
                await rh.Enviar("POST", "roles/", Json(new { nombre = Unico(), rol, permisos })).Rechaza(422, mensaje);
            }
        }

        Igual(antes, await rh.Enviar("GET", "roles/permisos").Espera(200));

        string[] Permisos(string rol) =>
            [.. originales[rol].GetProperty("permisos").EnumerateArray().Select(p => p.GetString()!)];
    }

    [Theory(SkipTestWithoutData = true)]
    [MemberData(nameof(Backend.Todos), MemberType = typeof(Backend))]
    public async Task Rechaza_datos_invalidos(string url)
    {
        using var rh = await Backend.Como(url, Rh);
        const string Ruta = $"roles/{IdInexistente}";

        await rh.Enviar("POST", "roles/", Json(new { nombre = Unico(), rol = "RH" }))
            .Rechaza(422, "Un rol nuevo no puede tener RH como rol base");
        await rh.Enviar("POST", "roles/", "{}").Rechaza(422, "body.nombre: Field required", "body.rol: Field required");
        await rh.Enviar("POST", "roles/", """{"nombre":"  ","rol":"SUPERVISOR","permisos":5}""").Rechaza(
            422,
            "body.nombre: String should have at least 1 character",
            "body.rol: Input should be 'RH', 'GERENCIA_GENERAL', 'GERENTE', 'COORDINADOR' or 'EMPLEADO'",
            "body.permisos: Input should be a valid set");
        await rh.Enviar("PATCH", Ruta, Json(new { nombre = new string('x', 51) }))
            .Rechaza(422, "body.nombre: String should have at most 50 characters");
        await rh.Enviar("PATCH", Ruta, """{"nombre":null}""").Rechaza(422, "body.nombre: Input should be a valid string");
        await rh.Enviar("PUT", $"{Ruta}/permisos", "{}").Rechaza(422, "body.permisos: Field required");
        await rh.Enviar("PUT", $"{Ruta}/permisos", """{"permisos":null}""")
            .Rechaza(422, "body.permisos: Input should be a valid set");
        Assert.Equal(
            ["body.permisos.1", "body.permisos.2"],
            Campos(await rh.Enviar("PUT", $"{Ruta}/permisos", """{"permisos":["usuarios.ver","no.existe",5]}""").Espera(422)));
        await rh.Enviar("PUT", $"roles/empleados/{IdInexistente}", "{}").Rechaza(422, "body.id_rol: Field required");
        Assert.Equal(["path.id_rol"], Campos(await rh.Enviar("DELETE", "roles/abc").Espera(422)));
        Assert.Equal(["path.id_empleado"], Campos(await rh.Enviar("GET", "roles/empleados/abc").Espera(422)));
    }

    [Theory(SkipTestWithoutData = true)]
    [MemberData(nameof(Backend.Todos), MemberType = typeof(Backend))]
    public async Task Solo_RH_administra_los_roles(string url)
    {
        using var rh = await Backend.Como(url, Rh);
        using var anonimo = Backend.Anonimo(url);
        const string Rol = $"roles/{IdInexistente}";
        const string Asignacion = $"roles/empleados/{IdInexistente}";
        var asignar = Json(new { id_rol = IdInexistente });
        (string Metodo, string Ruta, string Cuerpo)[] reservadas =
        [
            ("GET", "roles/permisos", "{}"), ("POST", "roles/", "{}"), ("PATCH", Rol, "{}"), ("DELETE", Rol, "{}"),
            ("PUT", $"{Rol}/permisos", "{}"), ("GET", Asignacion, "{}"), ("PUT", Asignacion, asignar),
            ("DELETE", Asignacion, "{}"),
        ];
        foreach (var (metodo, ruta, cuerpo) in reservadas.Append(("GET", "roles/", "{}")).Append(("GET", "roles/me", "{}")))
        {
            await anonimo.Enviar(metodo, ruta, cuerpo).Rechaza(401, "Not authenticated");
        }

        foreach (var cuenta in new[] { "direccion", "gerente.it", "coord.soporte", "soporte" })
        {
            using var cliente = await Backend.Como(url, cuenta);
            foreach (var (metodo, ruta, cuerpo) in reservadas)
            {
                await cliente.Enviar(metodo, ruta, cuerpo).Rechaza(403, SinPermiso);
            }

            Igual(await rh.Enviar("GET", "roles/").Espera(200), await cliente.Enviar("GET", "roles/").Espera(200));
            var mio = await cliente.Enviar("GET", "roles/me").Espera(200);
            var asignado = await cliente.Enviar("GET", $"roles/empleados/{mio.Id("id_empleado")}").Espera(200);
            Assert.Equal(mio.Id("id_rol"), asignado.Id("id_rol"));
        }
    }

    /// <summary>Con dos backends, cada persona usa uno distinto: el bloqueo debe servir entre ellos.</summary>
    [Theory(SkipTestWithoutData = true)]
    [MemberData(nameof(Backend.Todos), MemberType = typeof(Backend))]
    public async Task Siempre_queda_una_persona_de_RH(string url)
    {
        var una = await Backend.Como(url, Rh);
        var otra = await Backend.Como(Backend.Otro(url), OtraRh);
        var (rolRh, empleado) = (await IdRol(una, "RH"), await IdRol(una, "EMPLEADO"));
        var (rutaUna, rutaOtra) = (
            $"roles/empleados/{await Backend.IdEmpleado(una)}", $"roles/empleados/{await Backend.IdEmpleado(otra)}");

        for (var ronda = 0; ronda < 6; ronda++)
        {
            // En rondas alternas, quitando el rol y cambiándolo por otro.
            var respuestas = await Task.WhenAll(Quitar(una, rutaOtra), Quitar(otra, rutaUna));
            var codigos = respuestas.Select(r => (int)r.StatusCode).ToArray();
            var ganoUna = codigos[0] < 300;
            var (activa, suya, quitada) = ganoUna ? (una, rutaUna, rutaOtra) : (otra, rutaOtra, rutaUna);

            var quitarse = await activa.Enviar("DELETE", suya);
            var cambiarse = await activa.Enviar("PUT", suya, Json(new { id_rol = empleado }));
            await activa.Enviar("PUT", suya, Json(new { id_rol = rolRh })).Espera(200);
            await activa.Enviar("PUT", quitada, Json(new { id_rol = rolRh })).Espera(200);

            // A quien perdió se le niega por ser la última la otra persona, o porque ya no es de RH.
            Assert.Single(codigos, codigo => codigo < 300);
            Assert.Contains(codigos.Single(codigo => codigo >= 300), new[] { 403, 409 });
            await Task.FromResult(quitarse).Rechaza(409, UltimoRh);
            await Task.FromResult(cambiarse).Rechaza(409, UltimoRh);

            Task<HttpResponseMessage> Quitar(HttpClient cliente, string ruta) => ronda % 2 == 0
                ? cliente.Enviar("DELETE", ruta)
                : cliente.Enviar("PUT", ruta, Json(new { id_rol = empleado }));
        }
    }

    [Theory(SkipTestWithoutData = true)]
    [MemberData(nameof(Backend.Todos), MemberType = typeof(Backend))]
    public async Task Peticiones_simultaneas_no_duplican_roles_ni_asignaciones(string url)
    {
        using var rh = await Backend.Como(url, Rh);
        using var enOtro = await Backend.Como(Backend.Otro(url), Rh);
        var datos = Json(new { nombre = Unico(), rol = "EMPLEADO" });
        var altas = await Task.WhenAll(ALaVez(cliente => cliente.Enviar("POST", "roles/", datos)));
        Assert.Equal(Enumerable.Repeat(409, 7).Prepend(201), altas.Select(r => (int)r.StatusCode).Order());
        var creado = (await Task.FromResult(altas.Single(r => (int)r.StatusCode == 201)).Espera(201)).Id("id_rol");

        for (var ronda = 0; ronda < 3; ronda++)
        {
            var empleado = (await rh.Enviar("POST", "empleados/", "{}").Espera(201)).Id();
            var ruta = $"roles/empleados/{empleado}";
            foreach (var respuesta in await Task.WhenAll(
                ALaVez(cliente => cliente.Enviar("PUT", ruta, Json(new { id_rol = creado })))))
            {
                await Task.FromResult(respuesta).Espera(200);
            }

            await rh.Enviar("DELETE", $"empleados/{empleado}").Espera(204);
        }

        await rh.Enviar("DELETE", $"roles/{creado}").Espera(204);

        IEnumerable<Task<HttpResponseMessage>> ALaVez(Func<HttpClient, Task<HttpResponseMessage>> enviar) =>
            Enumerable.Range(0, 8).Select(n => enviar(n % 2 == 0 ? rh : enOtro));
    }

    /// <summary>Python no bloquea el rol: renombrarlo puede devolverle un permiso recién quitado.</summary>
    [Theory(SkipTestWithoutData = true)]
    [MemberData(nameof(Backend.Todos), MemberType = typeof(Backend))]
    public async Task Los_cambios_simultaneos_de_un_rol_no_se_pisan(string url)
    {
        Assert.SkipUnless(await Backend.EsCSharp(url), "Python no lo garantiza");
        using var rh = await Backend.Como(url, Rh);
        var empleado = (await rh.Enviar("POST", "empleados/", "{}").Espera(201)).Id();
        var asignacion = $"roles/empleados/{empleado}";
        for (var ronda = 0; ronda < 15; ronda++)
        {
            var id = (await rh.Enviar(
                "POST", "roles/", Json(new { nombre = Unico(), rol = "EMPLEADO", permisos = new[] { "usuarios.ver" } }))
                .Espera(201)).Id("id_rol");
            var nombre = Unico();
            await Task.WhenAll(
                rh.Enviar("PUT", $"roles/{id}/permisos", """{"permisos":[]}""").Espera(200),
                rh.Enviar("PATCH", $"roles/{id}", Json(new { nombre })).Espera(200));
            Igual(
                DeRol(id, nombre, "EMPLEADO", false),
                (await Lista(rh, "roles/permisos")).Single(r => r.Id("id_rol") == id));

            // Se asigna o se da de baja, pero nadie se queda con un rol dado de baja.
            var respuestas = await Task.WhenAll(
                rh.Enviar("PUT", asignacion, Json(new { id_rol = id })), rh.Enviar("DELETE", $"roles/{id}"));
            var codigos = respuestas.Select(r => (int)r.StatusCode).ToArray();
            Assert.True(codigos is [200, 409] or [404, 204], string.Join(", ", codigos));
            if (codigos[0] == 200)
            {
                await rh.Enviar("DELETE", asignacion).Espera(204);
                await rh.Enviar("DELETE", $"roles/{id}").Espera(204);
            }
        }

        await rh.Enviar("DELETE", $"empleados/{empleado}").Espera(204);
    }

    private static string Repetido(string nombre) => $"El nombre «{nombre}» ya lo usa otro rol, activo o dado de baja";

    private static object DeRol(Guid id_rol, string nombre, string rol, bool es_original, params string[] permisos) =>
        new { id_rol, nombre, rol, es_original, permisos };

    private static async Task<JsonElement[]> Lista(HttpClient cliente, string ruta) =>
        [.. (await cliente.Enviar("GET", ruta).Espera(200)).EnumerateArray()];

    private static async Task<Guid> IdRol(HttpClient cliente, string nombre) =>
        (await Lista(cliente, "roles/")).Single(r => r.GetProperty("nombre").GetString() == nombre).Id();
}
