using System.Text.Json;
using Certus.Api.Modules.Horarios.Domain;
using Certus.Api.Shared;
using Xunit;
using static Certus.Tests.Contrato.Equipos;
using static Certus.Tests.Contrato.Respuestas;

namespace Certus.Tests.Contrato;

[Collection(Backend.Coleccion)]
public sealed class HorariosContrato
{
    private const string Rh = "gerente.rh";
    private const string Asignaciones = "horarios/asignaciones";
    private const string Propio = "Otra persona debe cambiar tu horario";
    private const string SinPermiso = "No tienes permiso para realizar esta acción";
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
            new { id, nombre, activo = true, horas_semana = 40.08, maximo_semanal = 40, empleados = Array.Empty<object>() }, exceden.Single(h => h.Id() == id));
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
            ("POST", Asignaciones, "{}"),
            ("PATCH", $"{Asignaciones}/abc", "{}"),
            ("DELETE", $"{Asignaciones}/abc", null),
            ("PUT", "horarios/empleados/abc/dias/ayer", "{}"),
            ("DELETE", "horarios/empleados/abc/dias/ayer", null),
        ];

        var consultas = new[] { "horarios/", "horarios/semana", "horarios/empleados/abc", "horarios/empleados/abc/asignaciones" };
        foreach (var (metodo, ruta, cuerpo) in reservadas.Concat(consultas.Select(ruta => ("GET", ruta, (string?)null))))
        {
            await anonimo.Enviar(metodo, ruta, cuerpo).Rechaza(401, "Not authenticated");
        }

        foreach (var (metodo, ruta, cuerpo) in reservadas)
        {
            await empleado.Enviar(metodo, ruta, cuerpo).Rechaza(403, SinPermiso);
        }
    }

    [Theory(SkipTestWithoutData = true)]
    [MemberData(nameof(Backend.Todos), MemberType = typeof(Backend))]
    public async Task RH_asigna_horarios_fijos_temporales_y_de_un_dia(string url)
    {
        using var rh = await Backend.Como(url, Rh);
        var (_, _, ana, beto, _, _) = await CrearEquipo(url);
        var (fijo, temporal) = (await Crear(rh, Dias(1, 4)), await Crear(rh, Dias(2, 5)));
        var finDeSemana = await Crear(rh, Dias(6, 7));

        // El primero puede empezar en el pasado, y varias personas se asignan a la vez.
        var pasado = Hoy.AddDays(-20);
        await Asignar(rh, fijo, pasado, null, ana, beto).Rechaza(
            422, string.Join("; ", new[] { "Ana Pérez", "Beto Pérez" }.Select(
                nombre => $"{nombre}: Ese horario aún no tiene días el {pasado:yyyy-MM-dd}")));
        var creadas = (await Asignar(rh, fijo, Hoy, null, ana, beto).Espera(201)).EnumerateArray().ToArray();
        Assert.Equal([ana.Id, beto.Id], creadas.Select(a => a.Id("id_empleado")));
        Assert.All(creadas, a => Igual(
            new { id = a.Id(), id_empleado = a.Id("id_empleado"), id_horario = fijo, desde = Hoy, hasta = (DateOnly?)null,
                avisos = a.GetProperty("avisos") }, a));

        // Si una persona no puede, no se guarda ninguna.
        var suya = (await Asignar(rh, temporal, Lunes, Lunes.AddDays(6), ana).Espera(201))[0].Id();
        await Asignar(rh, temporal, Lunes.AddDays(6), Lunes.AddDays(8), beto, ana)
            .Rechaza(409, "Ana Pérez: Ya tiene un horario temporal en esas fechas");
        await Asignar(rh, temporal, Lunes.AddDays(6), Lunes.AddDays(8), beto).Espera(201);
        await Asignar(rh, fijo, Hoy, null, ana).Rechaza(409, "Ana Pérez: Ya tiene un horario fijo que empieza ese día");

        var movida = await rh.Enviar("PATCH", $"{Asignaciones}/{suya}", Json(new { hasta = Lunes.AddDays(13) })).Espera(200);
        Assert.Equal($"{Lunes.AddDays(13):yyyy-MM-dd}", movida.GetProperty("hasta").GetString());
        await Asignar(rh, temporal, Lunes.AddDays(13), Lunes.AddDays(20), ana).Espera(409);
        await rh.Enviar("PATCH", $"{Asignaciones}/{creadas[0].Id()}", Json(new { hasta = Lunes })).Rechaza(
            422, "Solo una asignación temporal tiene fecha final");
        await Borrar(rh, suya).Espera(204);
        await Borrar(rh, suya).Rechaza(404, $"Asignación con id {suya} no encontrada");

        // Un día: descansa el viernes y trabaja el domingo.
        var (viernes, domingo) = (Lunes.AddDays(4), Lunes.AddDays(6));
        Igual(
            new { id_empleado = ana.Id, fecha = viernes, descansa = true, entrada = (string?)null, salida = (string?)null,
                minutos_descanso = (int?)null, descanso_cuenta = (bool?)null, avisos = Array.Empty<string>() },
            await CambiarDia(rh, ana.Id, viernes, Descanso).Espera(200));
        await CambiarDia(rh, ana.Id, domingo, Trabajo("12:30")).Espera(200);
        var cambio = await CambiarDia(rh, ana.Id, domingo, Trabajo("16:30")).Espera(200);
        Assert.Equal("16:30", cambio.GetProperty("salida").GetString());
        Assert.Contains("Trabajar en domingo da derecho a una prima de al menos 25 %",
            cambio.GetProperty("avisos").EnumerateArray().Select(a => a.GetString()));
        await CambiarDia(rh, ana.Id, viernes, Trabajo("16:30")).Espera(422); // Serían 48 horas.
        await CambiarDia(rh, ana.Id, domingo, null).Espera(204);
        await CambiarDia(rh, ana.Id, domingo, null).Rechaza(404, $"No hay un cambio de horario el {domingo:yyyy-MM-dd}");

        // Cambiar el horario revisa a quien lo tiene: Beto trabaja también un sábado.
        await CambiarDia(rh, beto.Id, Lunes.AddDays(19), Trabajo("16:30")).Espera(200);
        await CambiarDias(rh, fijo, Lunes.AddDays(14), Dias(1, 5)).Rechaza(
            422, $"Beto Pérez: La semana del {Lunes.AddDays(14):yyyy-MM-dd} pasa del máximo de {Maximo(Lunes.AddDays(20).Year)} horas");
        await CambiarDias(rh, fijo, Lunes.AddDays(14), Dias(1, 3)).Espera(200);

        // Uno desactivado no se asigna.
        await rh.Enviar("PATCH", $"horarios/{finDeSemana}", """{"activo":false}""").Espera(200);
        await Asignar(rh, finDeSemana, Lunes, null, ana).Rechaza(422, "El horario está desactivado");
        await rh.Enviar("DELETE", $"empleados/{ana.Id}").Espera(409);
    }

    [Theory(SkipTestWithoutData = true)]
    [MemberData(nameof(Backend.Todos), MemberType = typeof(Backend))]
    public async Task Cada_quien_asigna_dentro_de_su_alcance_y_nunca_el_suyo(string url)
    {
        using var rh = await Backend.Como(url, Rh);
        var (_, coordinador, ana, _, _, _) = await CrearEquipo(url);
        var ajeno = new Persona(rh, await Backend.IdEmpleado(await Backend.Como(url, "desarrollo")));
        var horario = await Crear(rh, Dias(1, 5));
        await Asignar(coordinador.Cliente, horario, Hoy, null, ana).Rechaza(403, SinPermiso);
        var permisos = new[] { "vacaciones.aprobar", "horarios.asignar", "horarios.administrar" };
        var rol = (await rh.Enviar("POST", "roles/", Json(new { nombre = Unico(), rol = "COORDINADOR", permisos }))
            .Espera(201)).Id("id_rol");
        await rh.Enviar("PUT", $"roles/empleados/{coordinador.Id}", Json(new { id_rol = rol })).Espera(200);

        await Asignar(coordinador.Cliente, horario, Hoy, null, ana).Espera(201);
        await Asignar(coordinador.Cliente, horario, Hoy, null, ajeno).Rechaza(404, $"Empleado con id {ajeno.Id} no encontrado");
        await Asignar(coordinador.Cliente, horario, Hoy, null, coordinador).Rechaza(403, Propio);
        await CambiarDia(coordinador.Cliente, ana.Id, Lunes, Descanso).Espera(200);
        await CambiarDia(coordinador.Cliente, ajeno.Id, Lunes, Descanso).Rechaza(404, $"Empleado con id {ajeno.Id} no encontrado");
        await CambiarDia(coordinador.Cliente, coordinador.Id, Lunes, Descanso).Rechaza(403, Propio);
        await CambiarDia(coordinador.Cliente, coordinador.Id, Lunes, null).Rechaza(403, Propio);
        await Asignar(rh, horario, Hoy, null, new Persona(rh, await Backend.IdEmpleado(rh))).Rechaza(403, Propio);

        // Las de otras áreas responden como si no existieran.
        var ajena = (await Asignar(rh, horario, Lunes, null, ajeno).Espera(201))[0].Id();
        await Borrar(coordinador.Cliente, ajena).Rechaza(404, $"Asignación con id {ajena} no encontrada");
        await coordinador.Cliente.Enviar("PATCH", $"{Asignaciones}/{ajena}", Json(new { hasta = Lunes }))
            .Rechaza(404, $"Asignación con id {ajena} no encontrada");

        // Tampoco cambia el suyo al editar el horario que tiene.
        var propia = (await Asignar(rh, horario, Hoy, null, coordinador).Espera(201))[0].Id();
        await Borrar(coordinador.Cliente, propia).Rechaza(403, Propio);
        await CambiarDias(coordinador.Cliente, horario, Lunes, Dias(1, 4)).Rechaza(403, Propio);
        await CambiarDias(rh, horario, Lunes, Dias(1, 5, "16:31")).Espera(200);

        // La revisión solo nombra a las personas de su alcance.
        Assert.Equal(["Ana Pérez", "Carla Pérez"], await EnRevision(coordinador.Cliente));
        Assert.Contains("Ana Pérez", await EnRevision(rh));
        Assert.Equal(3, (await EnRevision(rh)).Length);
        await Borrar(rh, ajena).Espera(204);

        async Task<string?[]> EnRevision(HttpClient cliente) =>
        [
            .. (await Lista(cliente, "horarios/revision?anio=2030")).Single(h => h.Id() == horario)
                .GetProperty("empleados").EnumerateArray().Select(e => e.GetProperty("nombre").GetString()),
        ];
    }

    /// <summary>Cada cambio cabe por separado, pero juntos serían 48 horas.</summary>
    [Theory(SkipTestWithoutData = true)]
    [MemberData(nameof(Backend.Todos), MemberType = typeof(Backend))]
    public async Task Dos_cambios_simultaneos_no_pasan_juntos_el_maximo(string url)
    {
        using var rh = await Backend.Como(url, Rh);
        var (_, _, ana, _, _, _) = await CrearEquipo(url);
        await Asignar(rh, await Crear(rh, Dias(1, 4)), Hoy, null, ana).Espera(201);

        var respuestas = await Task.WhenAll(
            CambiarDia(rh, ana.Id, Lunes.AddDays(4), Trabajo("16:30")),
            CambiarDia(rh, ana.Id, Lunes.AddDays(5), Trabajo("16:30")));

        Assert.Equal([200, 422], respuestas.Select(r => (int)r.StatusCode).Order());
    }

    /// <summary>Quien asigna también se bloquea: si no, dos personas que se asignan entre sí se esperarían para siempre.</summary>
    [Theory(SkipTestWithoutData = true)]
    [MemberData(nameof(Backend.Todos), MemberType = typeof(Backend))]
    public async Task Asignaciones_y_cambios_cruzados_no_se_esperan_entre_si(string url)
    {
        using var rh = await Backend.Como(url, Rh);
        using var otra = await Backend.Como(url, "rh");
        var (deRh, deOtra) = (await Backend.IdEmpleado(rh), await Backend.IdEmpleado(otra));
        var (uno, dos) = (await Crear(rh, Dias(1, 4)), await Crear(rh, Dias(1, 4)));
        var (_, _, ana, beto, _, _) = await CrearEquipo(url);
        await Asignar(rh, uno, Hoy, null, ana, beto).Espera(201);

        for (var ronda = 0; ronda < 5; ronda++)
        {
            var fecha = Lunes.AddDays(7 * ronda);
            await Task.WhenAll(
                CambiarDia(rh, deOtra, fecha, Descanso).Espera(200),
                CambiarDia(otra, deRh, fecha, Descanso).Espera(200),
                CambiarDias(rh, uno, fecha, Dias(1, 3)).Espera(200),
                Asignar(otra, dos, fecha, fecha, beto, ana).Espera(201));
            await Task.WhenAll(
                CambiarDia(rh, deOtra, fecha, null).Espera(204), CambiarDia(otra, deRh, fecha, null).Espera(204));
        }
    }

    [Theory(SkipTestWithoutData = true)]
    [MemberData(nameof(Backend.Todos), MemberType = typeof(Backend))]
    public async Task Rechaza_asignaciones_invalidas(string url)
    {
        using var rh = await Backend.Como(url, Rh);
        var id = (await rh.Enviar("POST", "empleados/", "{}").Espera(201)).Id(); // Sin estatus: no está en activo.
        var horario = await Crear(rh, Dias(1, 5));
        var persona = new Persona(rh, id);

        await Campo("POST", Asignaciones, "{}", "body.id_horario", "body.empleados", "body.desde", "body.motivo");
        await Campo("POST", Asignaciones, """{"id_horario":1,"empleados":["x",2],"desde":"x","hasta":"x","motivo":" ","acuerdo":3,"y":1}""",
            "body.id_horario", "body.empleados.0", "body.empleados.1", "body.desde", "body.hasta", "body.motivo", "body.acuerdo", "body.y");
        foreach (var cantidad in new[] { 0, 101 })
        {
            var empleados = Enumerable.Range(0, cantidad).Select(_ => Guid.NewGuid());
            await Campo("POST", Asignaciones, Json(new { id_horario = horario, empleados, desde = Hoy, motivo = "x" }), "body.empleados");
        }

        await Campo("PATCH", $"{Asignaciones}/abc", "{}", "path.id_asignacion");
        await Campo("PATCH", $"{Asignaciones}/{id}", "{}", "body.hasta");
        await Campo("DELETE", $"{Asignaciones}/{id}", "{}", "body.motivo");
        await Campo("PUT", "horarios/empleados/abc/dias/ayer", "{}", "path.id_empleado", "path.fecha");
        var dia = $"horarios/empleados/{id}/dias/{Lunes:yyyy-MM-dd}";
        await Campo("PUT", dia, "{}", "body.descansa", "body.motivo");
        await Campo("DELETE", dia, """{"motivo":" ","x":1}""", "body.motivo", "body.x");
        await Campo("PUT", dia, """{"descansa":false,"motivo":"x"}""",
            "body.entrada", "body.salida", "body.minutos_descanso", "body.descanso_cuenta");
        await Campo("PUT", dia, """{"descansa":true,"motivo":"x","entrada":"08:00"}""", "body.entrada");

        await Asignar(rh, horario, Hoy, null, persona).Rechaza(422, $"{id}: No está en activo");
        await Asignar(rh, Guid.Empty, Hoy, null, persona).Rechaza(404, NoExiste);
        await Asignar(rh, horario, Hoy, null, new Persona(rh, Guid.Empty)).Rechaza(404, $"Empleado con id {IdInexistente} no encontrado");
        await rh.Enviar("PATCH", $"{Asignaciones}/{IdInexistente}", Json(new { hasta = Hoy }))
            .Rechaza(404, $"Asignación con id {IdInexistente} no encontrada");
        await CambiarDia(rh, id, DateOnly.MaxValue, Descanso).Espera(422);

        async Task Campo(string metodo, string destino, string cuerpo, params string[] campos) =>
            Assert.Equal(campos, Campos(await rh.Enviar(metodo, destino, cuerpo).Espera(422)));
    }

    [Theory(SkipTestWithoutData = true)]
    [MemberData(nameof(Backend.Todos), MemberType = typeof(Backend))]
    public async Task Muestra_cada_dia_con_su_origen_y_sin_lo_borrado(string url)
    {
        using var rh = await Backend.Como(url, Rh);
        var (_, coordinador, ana, _, _, _) = await CrearEquipo(url);
        var (fijo, temporal) = (await Crear(rh, Dias(1, 4)), await Crear(rh, Dias(2, 5, "15:30")));
        var fija = (await Asignar(rh, fijo, Hoy, null, ana).Espera(201))[0].Id();
        var (viernes, segunda) = (Lunes.AddDays(4), Lunes.AddDays(7));
        await CambiarDia(rh, ana.Id, viernes, Trabajo("12:30")).Espera(200);
        await CambiarDia(rh, ana.Id, Lunes, Descanso).Espera(200);
        var sustituye = (await Asignar(rh, temporal, segunda, segunda.AddDays(6), ana).Espera(201))[0].Id();

        Assert.Equal("SIN_HORARIO ", Assert.Single(await Turnos(Hoy.AddDays(-1), Hoy.AddDays(-1))));
        const string Fijo = "FIJO 08:00-16:30";
        const string Temporal = "TEMPORAL 08:00-15:30";
        string[] primera = ["CAMBIO ", Fijo, Fijo, Fijo, "CAMBIO 08:00-12:30", "FIJO ", "FIJO "];
        string[] sustituida = ["TEMPORAL ", Temporal, Temporal, Temporal, Temporal, "TEMPORAL ", "TEMPORAL "];
        Assert.Equal(primera.Concat(sustituida), await Turnos(Lunes, segunda.AddDays(6)));

        // Sus asignaciones, de la más reciente a la más antigua.
        var rutaAsignaciones = $"horarios/empleados/{ana.Id}/asignaciones";
        var suyas = await ana.Cliente.Enviar("GET", rutaAsignaciones).Espera(200);
        const string Acuerdo = "Contrato, cláusula 5";
        Igual(
            new object[]
            {
                new { id = sustituye, id_horario = temporal, desde = segunda, hasta = segunda.AddDays(6), motivo = "Prueba", acuerdo = Acuerdo },
                new { id = fija, id_horario = fijo, desde = Hoy, hasta = (DateOnly?)null, motivo = "Prueba", acuerdo = Acuerdo },
            },
            suyas);

        // Lo borrado deja de contar: vuelve a regir el fijo.
        await Borrar(rh, sustituye).Espera(204);
        await CambiarDia(rh, ana.Id, viernes, null).Espera(204);
        await CambiarDia(rh, ana.Id, Lunes, null).Espera(204);
        string[] normal = [Fijo, Fijo, Fijo, Fijo, "FIJO ", "FIJO ", "FIJO "];
        Assert.Equal(normal.Concat(normal), await Turnos(Lunes, segunda.AddDays(6)));

        // Desactivar un horario no se lo quita a quien ya lo tiene.
        await rh.Enviar("PATCH", $"horarios/{fijo}", """{"activo":false}""").Espera(200);
        Assert.Equal(normal, await Turnos(Lunes, Lunes.AddDays(6)));
        Assert.Equal([fija], (await Lista(coordinador.Cliente, rutaAsignaciones)).Select(a => a.Id()));

        async Task<string[]> Turnos(DateOnly desde, DateOnly hasta) =>
        [
            .. (await DiasDe(ana.Cliente, ana.Id, desde, hasta)).Select(dia => dia.GetProperty("entrada").GetString() is { } entrada
                ? $"{dia.GetProperty("origen")} {entrada}-{dia.GetProperty("salida")}"
                : $"{dia.GetProperty("origen")} "),
        ];
    }

    [Theory(SkipTestWithoutData = true)]
    [MemberData(nameof(Backend.Todos), MemberType = typeof(Backend))]
    public async Task Marca_los_descansos_oficiales_y_las_ausencias_aprobadas(string url)
    {
        using var rh = await Backend.Como(url, Rh);
        var (_, coordinador, ana, _, _, _) = await CrearEquipo(url);
        var (martes, jueves) = (Lunes.AddDays(1), Lunes.AddDays(3));
        var motivo = (await rh.Enviar("POST", "vacaciones/motivos-permiso", Json(new { nombre = Unico(), con_goce = true })).Espera(201)).Id();
        await Pedir(martes, martes.AddDays(1), null);
        var permiso = await Pedir(jueves, jueves.AddDays(1), motivo);
        await Pedir(Lunes.AddDays(8), Lunes.AddDays(9), null, aprobar: false);

        string?[] ausencias = [null, "VACACIONES", "VACACIONES", "PERMISO", "PERMISO", null, null];
        Assert.Equal(
            ausencias,
            (await DiasDe(ana.Cliente, ana.Id, Lunes, Lunes.AddDays(6))).Select(Ausencia));
        Assert.All(await DiasDe(rh, ana.Id, Lunes.AddDays(7), Lunes.AddDays(13)), dia => Assert.Null(Ausencia(dia)));
        await rh.Enviar("POST", $"vacaciones/solicitudes/{permiso}/cancelar").Espera(200);
        Assert.Null(Ausencia((await DiasDe(rh, ana.Id, jueves, jueves))[0]));

        // El domingo nunca es un descanso de ley: solo cuenta mientras RH lo tenga registrado.
        var domingo = Lunes.AddDays(6);
        var descanso = (await rh.Enviar(
            "POST", "calendario/", Json(new { titulo = "Puente", fecha = domingo, tipo = "DESCANSO_OFICIAL" })).Espera(201)).Id();
        Assert.True(await EsOficial());
        await rh.Enviar("DELETE", $"calendario/{descanso}").Espera(204);
        Assert.False(await EsOficial());

        async Task<bool> EsOficial() =>
            (await DiasDe(ana.Cliente, ana.Id, domingo, domingo))[0].GetProperty("descanso_oficial").GetBoolean();

        async Task<Guid> Pedir(DateOnly fecha_inicio, DateOnly fecha_fin, Guid? id_motivo, bool aprobar = true)
        {
            var id = (await ana.Cliente.Enviar(
                "POST", "vacaciones/solicitudes", Json(new { fecha_inicio, fecha_fin, id_motivo })).Espera(201)).Id();
            foreach (var aprobador in aprobar ? new[] { coordinador.Cliente, rh } : [])
            {
                await aprobador.Enviar("POST", $"vacaciones/solicitudes/{id}/aprobar").Espera(200);
            }

            return id;
        }

        static string? Ausencia(JsonElement dia) => dia.GetProperty("ausencia").GetString();
    }

    [Theory(SkipTestWithoutData = true)]
    [MemberData(nameof(Backend.Todos), MemberType = typeof(Backend))]
    public async Task Cada_quien_consulta_dentro_de_su_alcance(string url)
    {
        using var rh = await Backend.Como(url, Rh);
        var (gerente, coordinador, ana, beto, soporte, _) = await CrearEquipo(url);
        await Asignar(rh, await Crear(rh, Dias(1, 4)), Hoy, null, ana).Espera(201);
        var semana = $"horarios/semana?desde={Lunes.AddDays(2):yyyy-MM-dd}";

        // Desde cualquier día se muestra la semana completa, de lunes a domingo.
        var (filas, total) = await Semana(coordinador.Cliente, semana);
        Assert.Equal(["Ana Pérez", "Beto Pérez", "Carla Pérez"], Nombres(filas));
        Assert.Equal((3, 7), (total, filas[0].GetProperty("dias").GetArrayLength()));
        Igual(
            new
            {
                fecha = Lunes, origen = "FIJO", entrada = "08:00", salida = "16:30", minutos_descanso = 30, descanso_cuenta = false,
                descanso_oficial = filas[0].GetProperty("dias")[0].GetProperty("descanso_oficial"), ausencia = (string?)null,
            },
            filas[0].GetProperty("dias")[0]);
        Assert.Equal("SIN_HORARIO", filas[1].GetProperty("dias")[0].GetProperty("origen").GetString());

        Assert.Equal(["Ana Pérez", "Beto Pérez", "Carla Pérez", "Luis Pérez"], Nombres((await Semana(gerente.Cliente, semana)).Filas));
        Assert.Equal(["Ana Pérez"], Nombres((await Semana(ana.Cliente, semana)).Filas));
        var delArea = $"{semana}&id_departamento={soporte}";
        (filas, total) = await Semana(rh, $"{delArea}&limit=1&offset=1");
        Assert.Equal((3, "Beto Pérez"), (total, Assert.Single(Nombres(filas))));
        await rh.Enviar("PATCH", $"empleados/{beto.Id}", """{"estatus":"I"}""").Espera(200);
        Assert.Equal(["Ana Pérez", "Carla Pérez"], Nombres((await Semana(rh, delArea)).Filas));

        foreach (var ruta in new[] { "?desde=2027-01-01&hasta=2027-01-02", "/asignaciones" })
        {
            await coordinador.Cliente.Enviar("GET", $"horarios/empleados/{ana.Id}{ruta}").Espera(200);
            await ana.Cliente.Enviar("GET", $"horarios/empleados/{coordinador.Id}{ruta}")
                .Rechaza(404, $"Empleado con id {coordinador.Id} no encontrado");
            await rh.Enviar("GET", $"horarios/empleados/{IdInexistente}{ruta}")
                .Rechaza(404, $"Empleado con id {IdInexistente} no encontrado");
        }

        var suyo = $"horarios/empleados/{ana.Id}";
        await rh.Enviar("GET", $"{suyo}?desde=2027-01-02&hasta=2027-01-01")
            .Rechaza(422, "La fecha final no puede ser anterior a la inicial");
        await rh.Enviar("GET", $"{suyo}?desde=2027-01-01&hasta=2027-03-04").Rechaza(422, "El rango máximo es de 62 días");
        Assert.Equal(62, (await Lista(rh, $"{suyo}?desde=2027-01-01&hasta=2027-03-03")).Length);
        await rh.Enviar("GET", "horarios/semana?desde=9999-12-31").Espera(422);
        await rh.Enviar("GET", $"{suyo}?desde=9999-12-31&hasta=9999-12-31").Espera(200);
        await rh.Enviar("GET", $"{suyo}?desde=0001-01-01&hasta=0001-01-01").Espera(200);
        await Campo("horarios/empleados/abc?desde=x", "path.id_empleado", "query.desde", "query.hasta");
        await Campo("horarios/empleados/abc/asignaciones", "path.id_empleado");
        await Campo("horarios/semana?id_departamento=x&limit=0&offset=-1",
            "query.desde", "query.id_departamento", "query.limit", "query.offset");

        async Task Campo(string ruta, params string[] campos) =>
            Assert.Equal(campos, Campos(await rh.Enviar("GET", ruta).Espera(422)));

        static string?[] Nombres(JsonElement[] filas) => [.. filas.Select(fila => fila.GetProperty("nombre").GetString())];

        static async Task<(JsonElement[] Filas, int Total)> Semana(HttpClient cliente, string ruta)
        {
            var respuesta = await cliente.Enviar("GET", ruta);
            var filas = await Task.FromResult(respuesta).Espera(200);
            return ([.. filas.EnumerateArray()], int.Parse(respuesta.Headers.GetValues("X-Total-Count").Single()));
        }
    }

    private static Task<JsonElement[]> DiasDe(HttpClient cliente, Guid empleado, DateOnly desde, DateOnly hasta) =>
        Lista(cliente, $"horarios/empleados/{empleado}?desde={desde:yyyy-MM-dd}&hasta={hasta:yyyy-MM-dd}");

    private const string MotivoDeBorrado = """{"motivo":"Se capturó mal"}""";

    private static readonly object Descanso = new { descansa = true, motivo = "Trámite" };

    private static object Trabajo(string salida) => new
    {
        descansa = false, entrada = "08:00", salida, minutos_descanso = 30, descanso_cuenta = false, motivo = "Inventario",
    };

    private static int Maximo(int anio) => LimitesDeJornada.MaximoSemanal(anio) / 60;

    private static Task<HttpResponseMessage> Asignar(
        HttpClient cliente, Guid id_horario, DateOnly desde, DateOnly? hasta, params Persona[] personas) =>
        cliente.Enviar("POST", Asignaciones, Json(new
        {
            id_horario, empleados = personas.Select(p => p.Id), desde, hasta, motivo = "Prueba", acuerdo = "Contrato, cláusula 5",
        }));

    /// <param name="cambio">Null quita el cambio.</param>
    private static Task<HttpResponseMessage> CambiarDia(HttpClient cliente, Guid empleado, DateOnly fecha, object? cambio) =>
        cliente.Enviar(
            cambio is null ? "DELETE" : "PUT",
            $"horarios/empleados/{empleado}/dias/{fecha:yyyy-MM-dd}",
            cambio is null ? MotivoDeBorrado : Json(cambio));

    private static Task<HttpResponseMessage> Borrar(HttpClient cliente, Guid asignacion) =>
        cliente.Enviar("DELETE", $"{Asignaciones}/{asignacion}", MotivoDeBorrado);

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
