using System.Text.Json;
using Certus.Api.Shared;
using Xunit;
using static Certus.Tests.Contrato.Equipos;
using static Certus.Tests.Contrato.Respuestas;

namespace Certus.Tests.Contrato;

[Collection(Backend.Coleccion)]
public sealed class VacacionesContrato
{
    private const string Rh = "gerente.rh";
    private const string OtraRh = "rh";
    private const string Solicitudes = "vacaciones/solicitudes";
    private const string Motivos = "vacaciones/motivos-permiso";
    private const string Encimada = "Ya existe una solicitud pendiente o aprobada en esas fechas";
    private const string YaCambio = "La solicitud ya cambió de estado; consúltala de nuevo";
    private const string NoTeToca = "No te corresponde resolver el paso actual de la solicitud";
    private const string SinPermiso = "No tienes permiso para realizar esta acción";

    [Theory(SkipTestWithoutData = true)]
    [MemberData(nameof(Backend.Todos), MemberType = typeof(Backend))]
    public async Task Las_vacaciones_se_aprueban_por_pasos_y_descuentan_del_saldo(string url)
    {
        using var rh = await Backend.Como(url, Rh);
        var (gerente, coordinador, ana, beto, _, _) = await CrearEquipo(url);
        Igual(Saldo(12, 14, apartados: 0), await SaldoDe(ana));

        // De lunes a lunes: el domingo no cuenta.
        var creada = await Pedir(ana, Lunes(0), Lunes(1), " Viaje ").Espera(201);
        var id = creada.Id();
        EsReciente(creada.GetProperty("creada_en"));
        Igual(
            new
            {
                id,
                id_empleado = ana.Id,
                nombre_empleado = "Ana Pérez",
                fecha_inicio = Lunes(0),
                fecha_fin = Lunes(1),
                dias = 7,
                estatus = "PENDIENTE",
                comentario = "Viaje",
                id_motivo = (string?)null,
                nombre_motivo = (string?)null,
                con_goce = true,
                creada_en = creada.GetProperty("creada_en"),
                aprobaciones = new[] { Paso(1, "COORDINADOR"), Paso(2, "RH") },
            },
            creada);
        Igual(Saldo(12, 14, apartados: 7), await SaldoDe(ana));

        // Solo le toca a quien tiene el paso en turno.
        foreach (var ajeno in new[] { ana, beto, gerente, new Persona(rh, default) })
        {
            Assert.DoesNotContain(id, await Pendientes(ajeno.Cliente));
            await Resolver(ajeno.Cliente, id, "aprobar").Rechaza(403, NoTeToca);
        }

        Assert.Equal([id], await Pendientes(coordinador.Cliente));
        var intermedia = await Resolver(coordinador.Cliente, id, "aprobar").Espera(200);
        Assert.Equal("PENDIENTE", Estatus(intermedia));
        var paso = intermedia.GetProperty("aprobaciones")[0];
        EsReciente(paso.GetProperty("resuelta_en"));
        Igual(Paso(1, "COORDINADOR", "APROBADA", coordinador.Id, null, paso.GetProperty("resuelta_en")), paso);
        await Resolver(coordinador.Cliente, id, "aprobar").Rechaza(403, NoTeToca);
        Assert.Empty(await Pendientes(coordinador.Cliente));

        Assert.Contains(id, await Pendientes(rh));
        Assert.Equal("APROBADA", Estatus(await Resolver(rh, id, "aprobar").Espera(200)));
        Igual(Saldo(5, 14, apartados: 0), await SaldoDe(ana));
        await Resolver(rh, id, "aprobar").Rechaza(409, YaCambio);
        await Resolver(rh, id, "rechazar", new { motivo = "Tarde" }).Rechaza(409, YaCambio);

        // Descuenta primero del año más antiguo.
        await Aprobar(await Pedir(ana, Lunes(2), Lunes(3)).Espera(201), coordinador.Cliente, rh);
        Igual(Saldo(0, 12, apartados: 0), await SaldoDe(ana));

        await Resolver(ana.Cliente, id, "cancelar")
            .Rechaza(403, "Otra persona de RH debe cancelar una solicitud aprobada");
        await Resolver(beto.Cliente, id, "cancelar").Rechaza(403, "Solo puedes cancelar tus propias solicitudes");
        Assert.Equal("CANCELADA", Estatus(await Resolver(rh, id, "cancelar").Espera(200)));
        Igual(Saldo(7, 12, apartados: 0), await SaldoDe(ana));
        await Resolver(rh, id, "cancelar").Rechaza(409, YaCambio);
    }

    [Theory(SkipTestWithoutData = true)]
    [MemberData(nameof(Backend.Todos), MemberType = typeof(Backend))]
    public async Task Cada_rol_tiene_su_ruta_y_el_paso_sube_si_falta_el_encargado(string url)
    {
        using var rh = await Backend.Como(url, Rh);
        var equipo = await CrearEquipo(url);

        await TieneRuta(equipo.Coordinador.Cliente, "GERENTE", "RH");
        await TieneRuta(equipo.Gerente.Cliente, "GERENCIA_GENERAL", "RH");
        foreach (var (cuenta, ruta) in new[]
        {
            ("direccion", "RH"), ("rh", "GERENTE_RH"), ("gerente.rh", "GERENCIA_GENERAL"),
        })
        {
            await TieneRuta(await Backend.Como(url, cuenta), ruta);
        }

        // Con el coordinador en funciones, el gerente no se adelanta; sin él, el paso ya creado le toca.
        var id = (await Pedir(equipo.Ana, Lunes(0), Lunes(0)).Espera(201)).Id();
        await Resolver(equipo.Gerente.Cliente, id, "aprobar").Rechaza(403, NoTeToca);
        await rh.Enviar("DELETE", $"departamentos-jefes/{equipo.JefaturaDeSoporte}").Espera(204);
        await Resolver(equipo.Coordinador.Cliente, id, "aprobar").Rechaza(403, NoTeToca);
        Assert.Equal([id], await Pendientes(equipo.Gerente.Cliente));
        await Resolver(equipo.Gerente.Cliente, id, "aprobar").Espera(200);
        await TieneRuta(equipo.Beto.Cliente, "GERENTE", "RH");

        // Si también se va el gerente, sube a Gerencia General.
        id = (await Pedir(equipo.Beto, Lunes(2), Lunes(2)).Espera(201)).Id();
        await rh.Enviar("PATCH", $"empleados/{equipo.Gerente.Id}", """{"estatus":"I"}""").Espera(200);
        using var direccion = await Backend.Como(url, "direccion");
        Assert.Contains(id, await Pendientes(direccion));
        await Resolver(direccion, id, "aprobar").Espera(200);
        await TieneRuta(equipo.Beto.Cliente, "GERENCIA_GENERAL", "RH");

        async Task TieneRuta(HttpClient cliente, params string[] niveles)
        {
            var creada = await Pedir(new Persona(cliente, default), Lunes(4), Lunes(4)).Espera(201);
            Assert.Equal(
                niveles, creada.GetProperty("aprobaciones").EnumerateArray().Select(p => p.GetProperty("nivel").GetString()));
            await Resolver(cliente, creada.Id(), "aprobar").Rechaza(403, NoTeToca); // Nadie resuelve la suya.
            await Resolver(cliente, creada.Id(), "cancelar").Espera(200);
        }
    }

    [Theory(SkipTestWithoutData = true)]
    [MemberData(nameof(Backend.Todos), MemberType = typeof(Backend))]
    public async Task Rechazar_o_cancelar_termina_la_solicitud_y_libera_los_dias(string url)
    {
        using var rh = await Backend.Como(url, Rh);
        var (_, coordinador, ana, beto, _, _) = await CrearEquipo(url);
        var id = (await Pedir(ana, Lunes(0), Lunes(0)).Espera(201)).Id();

        Assert.Equal(["body.motivo"], Campos(await Resolver(coordinador.Cliente, id, "rechazar", new { motivo = " " }).Espera(422)));
        await Resolver(beto.Cliente, id, "rechazar", new { motivo = "No" }).Rechaza(403, NoTeToca);
        await Resolver(rh, id, "cancelar").Rechaza(403, "Solo el solicitante cancela una solicitud pendiente");
        var rechazada = await Resolver(coordinador.Cliente, id, "rechazar", new { motivo = " Cierre " }).Espera(200);
        Assert.Equal("RECHAZADA", Estatus(rechazada));
        Assert.Equal("Cierre", rechazada.GetProperty("aprobaciones")[0].GetProperty("motivo").GetString());
        await Resolver(ana.Cliente, id, "cancelar").Rechaza(409, YaCambio);

        // Las fechas y los días quedan libres.
        id = (await Pedir(ana, Lunes(0), Lunes(0)).Espera(201)).Id();
        Assert.Equal("CANCELADA", Estatus(await Resolver(ana.Cliente, id, "cancelar").Espera(200)));
        Igual(Saldo(12, 14, apartados: 0), await SaldoDe(ana));

        foreach (var accion in new[] { "aprobar", "rechazar", "cancelar" })
        {
            await Resolver(rh, Guid.Empty, accion, new { motivo = "No" })
                .Rechaza(404, $"Solicitud de vacaciones con id {IdInexistente} no encontrada");
            Assert.Equal(
                ["path.id_solicitud"],
                Campos(await rh.Enviar("POST", $"{Solicitudes}/abc/{accion}", """{"motivo":"No"}""").Espera(422)));
        }
    }

    [Theory(SkipTestWithoutData = true)]
    [MemberData(nameof(Backend.Todos), MemberType = typeof(Backend))]
    public async Task Rechaza_las_solicitudes_que_no_cumplen_las_reglas(string url)
    {
        using var rh = await Backend.Como(url, Rh);
        var (_, _, ana, _, soporte, _) = await CrearEquipo(url);
        var hoy = TimeProvider.System.Hoy();

        await Pedir(ana, Lunes(1), Lunes(0)).Rechaza(422, "La fecha final no puede ser anterior a la inicial");
        await Pedir(ana, Lunes(0), Lunes(0).AddDays(366)).Rechaza(422, "El rango máximo es de 366 días");
        await Pedir(ana, hoy.AddDays(-1), hoy).Rechaza(422, "Las vacaciones no pueden empezar en una fecha pasada");
        await Pedir(ana, Lunes(0).AddDays(-1), Lunes(0).AddDays(-1)).Rechaza(422, "El rango no incluye ningún día laborable");
        await Pedir(ana, new DateOnly(Anio, 9, 16), new DateOnly(Anio, 9, 16))
            .Rechaza(422, "El rango no incluye ningún día laborable");
        await Pedir(ana, Lunes(0), Lunes(5)).Rechaza(409, "Saldo insuficiente: se solicitan 31 días y hay 26 disponibles");
        await Pedir(ana, Lunes(0), Lunes(1)).Espera(201);
        await Pedir(ana, Lunes(1), Lunes(2)).Rechaza(409, Encimada);
        await Pedir(ana, Lunes(2), Lunes(5)).Espera(201);
        await Pedir(ana, Lunes(6), Lunes(6)).Rechaza(409, "Saldo insuficiente: se solicitan 1 días y hay 0 disponibles");

        // Un descanso que registró RH tampoco cuenta.
        var descanso = (await rh.Enviar(
            "POST", "calendario/", Json(new { titulo = "Puente", fecha = Lunes(6), tipo = "DESCANSO_OFICIAL" })).Espera(201)).Id();
        await Pedir(ana, Lunes(6), Lunes(6)).Rechaza(422, "El rango no incluye ningún día laborable");
        await rh.Enviar("DELETE", $"calendario/{descanso}").Espera(204);

        await Editar(new { alta = (string?)null });
        const string SinAlta = "El empleado no tiene fecha de alta; RH debe registrarla";
        await ana.Cliente.Enviar("GET", "vacaciones/saldo").Rechaza(422, SinAlta);
        await Editar(new { id_departamento = (string?)null });
        await Pedir(ana, Lunes(8), Lunes(8)).Rechaza(422, SinAlta);
        await Editar(new { alta = Alta(0) });
        await Pedir(ana, Lunes(8), Lunes(8)).Rechaza(422, "El empleado no tiene departamento; RH debe asignarlo");
        await Editar(new { id_departamento = soporte });
        Igual(
            new { anios_servicio = 0, por_anio = new { }, apartados = 26, disponibles = -26 }, await SaldoDe(ana));

        Assert.Equal(["body.fecha_inicio", "body.fecha_fin"], Campos(await ana.Cliente.Enviar("POST", Solicitudes, "{}").Espera(422)));
        Assert.Equal(
            ["body.fecha_inicio", "body.comentario", "body.id_motivo"],
            Campos(await ana.Cliente.Enviar(
                "POST",
                Solicitudes,
                Json(new { fecha_inicio = "2027-02-30", fecha_fin = Lunes(0), comentario = new string('x', 256), id_motivo = "x" }))
                .Espera(422)));

        Task Editar(object datos) => rh.Enviar("PATCH", $"empleados/{ana.Id}", Json(datos)).Espera(200);
    }

    [Theory(SkipTestWithoutData = true)]
    [MemberData(nameof(Backend.Todos), MemberType = typeof(Backend))]
    public async Task Un_permiso_respeta_los_topes_de_su_motivo_y_no_toca_el_saldo(string url)
    {
        using var rh = await Backend.Como(url, Rh);
        var (_, coordinador, ana, _, _, _) = await CrearEquipo(url);
        var hoy = TimeProvider.System.Hoy();
        var nombre = Unico();
        var motivo = await CrearMotivo(rh, nombre, conGoce: false);
        await Tope(rh, motivo, hoy.Year, new { periodo = "SEMESTRAL", dias_por_periodo = 2 }).Espera(200);

        // Usa el tope vigente del año anterior. El 30 de junio termina el primer semestre.
        var (inicio, fin) = (new DateOnly(Anio, 1, 1), new DateOnly(Anio, 6, 30));
        var periodo = $"del {inicio:dd'/'MM'/'yyyy} al {fin:dd'/'MM'/'yyyy}";
        await Pedir(ana, Lunes(0), Lunes(0).AddDays(2), motivo: motivo)
            .Rechaza(409, $"{nombre}: se solicitan 3 días y hay 2 días disponibles {periodo}");
        var creado = await Pedir(ana, Lunes(0), Lunes(0), motivo: motivo).Espera(201);
        Igual(motivo, creado.GetProperty("id_motivo"));
        Igual(nombre, creado.GetProperty("nombre_motivo"));
        Igual(false, creado.GetProperty("con_goce"));
        Igual(Saldo(12, 14, apartados: 0), await SaldoDe(ana));
        await Pedir(ana, Lunes(0), Lunes(0)).Rechaza(409, Encimada); // Tampoco con unas vacaciones.
        await Pedir(ana, Lunes(1), Lunes(1).AddDays(1), motivo: motivo)
            .Rechaza(409, $"{nombre}: se solicitan 2 días y hay 1 días disponibles {periodo}");
        await Pedir(ana, fin, fin.AddDays(1), motivo: motivo).Rechaza(
            422, $"El permiso cruza dos periodos; el primero termina el {fin:dd'/'MM'/'yyyy}. Haz una solicitud por cada uno");
        await Pedir(ana, Lunes(5), Lunes(5).AddDays(1), motivo: motivo).Espera(201); // Otro semestre.
        await Aprobar(creado, coordinador.Cliente, rh);
        Igual(Saldo(12, 14, apartados: 0), await SaldoDe(ana));

        // Cada año usa su tope.
        await Tope(rh, motivo, Anio, new { periodo = "ANUAL", dias_por_solicitud = 1 }).Espera(200);
        await Pedir(ana, Lunes(7), Lunes(7).AddDays(1), motivo: motivo)
            .Rechaza(409, $"{nombre} permite máximo 1 días por solicitud");
        await Pedir(ana, Lunes(7), Lunes(7), motivo: motivo).Espera(201);

        // Se registra después, pero no más de 30 días.
        await Pedir(ana, hoy.AddDays(-31), hoy.AddDays(-31), motivo: motivo)
            .Rechaza(422, "Un permiso se registra máximo 30 días después");

        // El uso del periodo actual, con la fecha del permiso y no la del registro.
        var dia = await DiaLaborableDelPeriodo(rh, hoy);
        await Pedir(ana, dia, dia, motivo: motivo).Espera(201);
        var (desde, hasta) = hoy.Month <= 6
            ? (new DateOnly(hoy.Year, 1, 1), new DateOnly(hoy.Year, 6, 30))
            : (new DateOnly(hoy.Year, 7, 1), new DateOnly(hoy.Year, 12, 31));
        var tope = new { anio = hoy.Year, periodo = "SEMESTRAL", dias_por_periodo = (int?)2, dias_por_solicitud = (int?)null };
        var siguiente = new { anio = Anio, periodo = "ANUAL", dias_por_periodo = (int?)null, dias_por_solicitud = (int?)1 };
        Igual(
            new
            {
                id = motivo,
                nombre,
                con_goce = false,
                activo = true,
                topes = new object[] { tope, siguiente },
                tope_vigente = tope,
                periodo_desde = desde,
                periodo_hasta = hasta,
                usados = 1,
                disponibles = 1,
            },
            (await ListaDeMotivos(ana.Cliente)).Single(m => m.Id() == motivo));

        await rh.Enviar("PATCH", $"{Motivos}/{motivo}", """{"activo":false}""").Espera(200);
        await Pedir(ana, Lunes(9), Lunes(9), motivo: motivo).Rechaza(422, $"El motivo {nombre} ya no está disponible");
        await Pedir(ana, Lunes(9), Lunes(9), motivo: Guid.Empty)
            .Rechaza(404, $"Motivo de permiso con id {IdInexistente} no encontrado");
    }

    [Theory(SkipTestWithoutData = true)]
    [MemberData(nameof(Backend.Todos), MemberType = typeof(Backend))]
    public async Task RH_administra_los_motivos(string url)
    {
        using var rh = await Backend.Como(url, Rh);
        using var empleado = await Backend.Como(url, "soporte");
        var hoy = TimeProvider.System.Hoy();
        var (nombre, otro) = (Unico(), Unico());
        var creado = await rh.Enviar("POST", Motivos, Json(new { nombre = $" {nombre} ", con_goce = true })).Espera(201);
        var id = creado.Id();
        Igual(new { id, nombre, con_goce = true, activo = true, topes = Array.Empty<object>() }, creado);
        var listado = (await ListaDeMotivos(empleado)).Single(m => m.Id() == id);
        Assert.All(
            ["tope_vigente", "periodo_desde", "periodo_hasta", "usados", "disponibles"],
            campo => Assert.Equal(JsonValueKind.Null, listado.GetProperty(campo).ValueKind));

        var repetido = $"Ya existe un motivo de permiso llamado {nombre.ToUpperInvariant()}";
        await rh.Enviar("POST", Motivos, Json(new { nombre = nombre.ToUpperInvariant(), con_goce = true })).Rechaza(409, repetido);
        var segundo = await CrearMotivo(rh, otro, conGoce: false);
        await rh.Enviar("PATCH", $"{Motivos}/{segundo}", Json(new { nombre = nombre.ToUpperInvariant() })).Rechaza(409, repetido);
        Igual(
            new { id = segundo, nombre = otro.ToUpperInvariant(), con_goce = false, activo = false, topes = Array.Empty<object>() },
            await rh.Enviar("PATCH", $"{Motivos}/{segundo}", Json(new { nombre = otro.ToUpperInvariant(), activo = false })).Espera(200));
        Assert.Contains(segundo, (await ListaDeMotivos(rh)).Select(m => m.Id())); // RH ve también los inactivos.
        Assert.DoesNotContain(segundo, (await ListaDeMotivos(empleado)).Select(m => m.Id()));

        await Tope(rh, id, hoy.Year + 1, new { periodo = "ANUAL", dias_por_periodo = 5, dias_por_solicitud = 2 }).Espera(200);
        await Tope(rh, id, hoy.Year, new { periodo = "SEMESTRAL" }).Espera(200);
        var corregido = await Tope(rh, id, hoy.Year + 1, new { periodo = "ANUAL", dias_por_periodo = 366 }).Espera(200);
        var topes = new object[]
        {
            new { anio = hoy.Year, periodo = "SEMESTRAL", dias_por_periodo = (int?)null, dias_por_solicitud = (int?)null },
            new { anio = hoy.Year + 1, periodo = "ANUAL", dias_por_periodo = (int?)366, dias_por_solicitud = (int?)null },
        };
        Igual(new { id, nombre, con_goce = true, activo = true, topes }, corregido);
        Igual(topes, (await ListaDeMotivos(rh)).Single(m => m.Id() == id).GetProperty("topes"));

        await Tope(rh, id, hoy.Year - 1, new { periodo = "ANUAL" }).Rechaza(422, "No se pueden cambiar los topes de años pasados");
        var noExiste = $"Motivo de permiso con id {IdInexistente} no encontrado";
        await Tope(rh, Guid.Empty, hoy.Year, new { periodo = "ANUAL" }).Rechaza(404, noExiste);
        await rh.Enviar("PATCH", $"{Motivos}/{IdInexistente}", """{"activo":true}""").Rechaza(404, noExiste);

        await Campo("POST", Motivos, "{}", "body.nombre", "body.con_goce");
        await Campo("POST", Motivos, """{"nombre":" ","con_goce":null,"activo":true}""", "body.nombre", "body.con_goce", "body.activo");
        await Campo("PATCH", $"{Motivos}/{id}", "{}", "body");
        await Campo("PATCH", $"{Motivos}/{id}", """{"nombre":null}""", "body");
        await Campo("PATCH", $"{Motivos}/{id}", """{"con_goce":false}""", "body.con_goce");
        await Campo("PATCH", $"{Motivos}/abc", """{"activo":true}""", "path.id_motivo");
        await Campo("PUT", $"{Motivos}/abc/topes/1999", """{"periodo":"ANUAL"}""", "path.id_motivo", "path.anio");
        await Campo("PUT", $"{Motivos}/{id}/topes/x", """{"periodo":"ANUAL"}""", "path.anio");
        await Campo(
            "PUT",
            $"{Motivos}/{id}/topes/{hoy.Year}",
            """{"periodo":"MENSUAL","dias_por_periodo":0,"dias_por_solicitud":367,"anio":2030}""",
            "body.periodo",
            "body.dias_por_periodo",
            "body.dias_por_solicitud",
            "body.anio");

        await rh.Enviar("PATCH", $"{Motivos}/{id}", """{"activo":false}""").Espera(200);

        async Task Campo(string metodo, string ruta, string cuerpo, params string[] campos) =>
            Assert.Equal(campos, Campos(await rh.Enviar(metodo, ruta, cuerpo).Espera(422)));
    }

    [Theory(SkipTestWithoutData = true)]
    [MemberData(nameof(Backend.Todos), MemberType = typeof(Backend))]
    public async Task El_saldo_de_otra_persona_se_ajusta_dentro_del_alcance(string url)
    {
        using var rh = await Backend.Como(url, Rh);
        var (_, coordinador, ana, _, _, _) = await CrearEquipo(url);
        var desarrollo = await Backend.IdEmpleado(await Backend.Como(url, "desarrollo"));

        Igual(Saldo(0, 14, apartados: 0), await Ajustar(rh, ana.Id, 1, -12).Espera(201));
        Igual(Saldo(3, 14, apartados: 0), await Ajustar(rh, ana.Id, 1, 3).Espera(201));
        await Ajustar(rh, ana.Id, 1, -4).Rechaza(422, "Al año 1 solo le quedan 3 días");
        await Ajustar(rh, ana.Id, 3, 1).Rechaza(422, "El empleado tiene 2 años de servicio cumplidos");
        await Ajustar(rh, ana.Id, 1, 0).Rechaza(422, "El ajuste no puede ser de 0 días");
        await Ajustar(rh, await Backend.IdEmpleado(rh), 1, 1).Rechaza(403, "Otra persona de RH debe ajustar tu saldo");
        await Ajustar(rh, Guid.Empty, 1, 1).Rechaza(404, $"Empleado con id {IdInexistente} no encontrado");
        Assert.Equal(
            ["body.id_empleado", "body.anio_servicio", "body.dias", "body.motivo"],
            Campos(await rh.Enviar("POST", "vacaciones/ajustes", "{}").Espera(422)));
        Assert.Equal(
            ["body.anio_servicio", "body.dias", "body.motivo"],
            Campos(await rh.Enviar(
                "POST", "vacaciones/ajustes", Json(new { id_empleado = ana.Id, anio_servicio = 101, dias = -367, motivo = " " }))
                .Espera(422)));

        // Con los permisos pero sin ser RH, solo a quien está a su cargo.
        await Ajustar(coordinador.Cliente, ana.Id, 1, 1).Rechaza(403, SinPermiso);
        var rol = (await rh.Enviar("POST", "roles/", Json(new
        {
            nombre = Unico(),
            rol = "COORDINADOR",
            permisos = new[] { "vacaciones.aprobar", "vacaciones.ajustar_saldo", "vacaciones.cancelar_aprobadas", "vacaciones.ver_todas" },
        })).Espera(201)).Id("id_rol");
        await rh.Enviar("PUT", $"roles/empleados/{coordinador.Id}", Json(new { id_rol = rol })).Espera(200);
        Igual(Saldo(4, 14, apartados: 0), await Ajustar(coordinador.Cliente, ana.Id, 1, 1).Espera(201));
        await Ajustar(coordinador.Cliente, desarrollo, 1, 1).Rechaza(404, $"Empleado con id {desarrollo} no encontrado");
        await Ajustar(coordinador.Cliente, coordinador.Id, 1, 1).Rechaza(403, "Otra persona de RH debe ajustar tu saldo");

        var suya = await Pedir(ana, Lunes(0), Lunes(0)).Espera(201);
        await Aprobar(suya, coordinador.Cliente, rh);
        using var otroEmpleado = await Backend.Como(url, "desarrollo");
        var ajena = (await Pedir(new Persona(otroEmpleado, desarrollo), Lunes(9), Lunes(9)).Espera(201)).Id();
        Assert.Contains(ajena, (await Listar(coordinador.Cliente, $"id_empleado={desarrollo}")).Ids);
        await Resolver(coordinador.Cliente, ajena, "cancelar").Rechaza(403, "El solicitante no pertenece a tu área");
        await Resolver(coordinador.Cliente, suya.Id(), "cancelar").Espera(200);
        await Resolver(otroEmpleado, ajena, "cancelar").Espera(200);
    }

    [Theory(SkipTestWithoutData = true)]
    [MemberData(nameof(Backend.Todos), MemberType = typeof(Backend))]
    public async Task Filtra_y_pagina_las_solicitudes(string url)
    {
        using var rh = await Backend.Como(url, Rh);
        var (_, coordinador, ana, beto, _, _) = await CrearEquipo(url);
        var motivo = await CrearMotivo(rh, Unico(), conGoce: true);
        var primera = (await Pedir(ana, Lunes(0), Lunes(1)).Espera(201)).Id();
        var permiso = (await Pedir(ana, Lunes(2), Lunes(2), motivo: motivo).Espera(201)).Id();
        var ultima = (await Pedir(ana, Lunes(4), Lunes(4)).Espera(201)).Id();
        var deBeto = (await Pedir(beto, Lunes(0), Lunes(0)).Espera(201)).Id();
        await Resolver(ana.Cliente, ultima, "cancelar").Espera(200);

        // La más reciente primero.
        var suyas = $"id_empleado={ana.Id}";
        await Encuentra(rh, suyas, 3, ultima, permiso, primera);
        await Encuentra(rh, $"{suyas}&limit=1&offset=1", 3, permiso);
        await Encuentra(rh, $"{suyas}&limit=5&offset=9", 3);
        await Encuentra(rh, $"{suyas}&estatus=CANCELADA", 1, ultima);
        await Encuentra(rh, $"{suyas}&tipo=PERMISO", 1, permiso);
        await Encuentra(rh, $"{suyas}&tipo=VACACIONES&estatus=PENDIENTE", 1, primera);
        await Encuentra(rh, $"{suyas}&desde={Lunes(1):yyyy-MM-dd}&hasta={Lunes(2):yyyy-MM-dd}", 2, permiso, primera);
        await Encuentra(rh, $"{suyas}&buscar=PEREZ%20ana", 3, ultima, permiso, primera);
        await Encuentra(rh, $"{suyas}&buscar=beto", 0);

        // Quien no ve todas recibe solo las suyas, aunque pida otras.
        await Encuentra(ana.Cliente, "", 3, ultima, permiso, primera);
        await Encuentra(ana.Cliente, $"id_empleado={beto.Id}", 0);
        await Encuentra(coordinador.Cliente, suyas, 0);
        await Encuentra(beto.Cliente, $"id_empleado={beto.Id}", 1, deBeto);

        await rh.Enviar("GET", $"{Solicitudes}?desde={Lunes(1):yyyy-MM-dd}&hasta={Lunes(0):yyyy-MM-dd}")
            .Rechaza(422, "La fecha inicial no puede ser posterior a la final");
        var invalidos = Campos(await rh.Enviar(
            "GET",
            $"{Solicitudes}?limit=0&offset=-1&estatus=x&desde=x&hasta=x&id_empleado=x&buscar={new string('a', 101)}&tipo=x")
            .Espera(422));
        Assert.Equal(
            ["query.buscar", "query.desde", "query.estatus", "query.hasta", "query.id_empleado", "query.limit", "query.offset", "query.tipo"],
            invalidos.Order());

        async Task Encuentra(HttpClient cliente, string filtro, int total, params Guid[] esperadas)
        {
            var (ids, recibido) = await Listar(cliente, filtro);
            Assert.Equal(esperadas, ids);
            Assert.Equal(total, recibido);
        }
    }

    [Theory(SkipTestWithoutData = true)]
    [MemberData(nameof(Backend.Todos), MemberType = typeof(Backend))]
    public async Task Exige_sesion_rol_y_permiso(string url)
    {
        using var rh = await Backend.Como(url, Rh);
        using var anonimo = Backend.Anonimo(url);
        const string Solicitud = $"{Solicitudes}/{IdInexistente}";
        var deRh = new[]
        {
            ("POST", "vacaciones/ajustes"), ("POST", Motivos), ("PATCH", $"{Motivos}/{IdInexistente}"),
            ("PUT", $"{Motivos}/{IdInexistente}/topes/2030"),
        };
        var deTodos = new[]
        {
            ("GET", "vacaciones/saldo"), ("GET", "vacaciones/estimado"), ("GET", Solicitudes), ("POST", Solicitudes), ("GET", "vacaciones/pendientes"),
            ("GET", Motivos), ("POST", $"{Solicitud}/aprobar"), ("POST", $"{Solicitud}/rechazar"), ("POST", $"{Solicitud}/cancelar"),
        };

        var cuenta = await Cuentas.CrearCuenta(rh);
        using var sinRol = await Cuentas.Entrar(url, cuenta);
        foreach (var (metodo, ruta) in deRh.Concat(deTodos))
        {
            await anonimo.Enviar(metodo, ruta, "{}").Rechaza(401, "Not authenticated");
            await sinRol.Enviar(metodo, ruta, "{}").Rechaza(403, "El empleado no tiene un rol asignado");
        }

        foreach (var nombre in new[] { "direccion", "gerente.it", "coord.soporte", "soporte" })
        {
            using var cliente = await Backend.Como(url, nombre);
            foreach (var (metodo, ruta) in deRh)
            {
                await cliente.Enviar(metodo, ruta, "{}").Rechaza(403, SinPermiso);
            }
        }

        await Cuentas.Borrar(rh, cuenta);
    }

    [Theory(SkipTestWithoutData = true)]
    [MemberData(nameof(Backend.Todos), MemberType = typeof(Backend))]
    public async Task Peticiones_simultaneas_no_gastan_dos_veces_el_saldo(string url)
    {
        using var rh = await Backend.Como(url, Rh);
        using var otraRh = await Backend.Como(url, OtraRh);
        var (_, coordinador, ana, beto, _, _) = await CrearEquipo(url);

        // La misma solicitud varias veces.
        var iguales = await ALaVez(6, n => Pedir(ana, Lunes(0), Lunes(0)));
        Assert.Equal([201, 409, 409, 409, 409, 409], iguales);
        Igual(Saldo(12, 14, apartados: 1), await SaldoDe(ana));

        // Ajustes que agotan un año.
        var ajustes = await ALaVez(4, n => Ajustar(rh, ana.Id, 1, -12));
        Assert.Equal([201, 422, 422, 422], ajustes);
        Igual(Saldo(0, 14, apartados: 1), await SaldoDe(ana));

        // Dos personas de RH resuelven el mismo paso.
        var suya = (await Listar(ana.Cliente, "")).Ids.Single();
        await Resolver(coordinador.Cliente, suya, "aprobar").Espera(200);
        Assert.Equal(new[] { 200, 409 }.AsEnumerable(), await ALaVez(2, n => Resolver(n == 0 ? rh : otraRh, suya, "aprobar")));
        Igual(Saldo(0, 13, apartados: 0), await SaldoDe(ana));

        // La cancelan a la vez: los días se devuelven una sola vez.
        Assert.Equal(new[] { 200, 409 }.AsEnumerable(), await ALaVez(2, n => Resolver(n == 0 ? rh : otraRh, suya, "cancelar")));
        Assert.Equal(14, (await SaldoDe(ana)).GetProperty("disponibles").GetInt32());

        // Dos aprobaciones que juntas exceden lo que quedó después de un ajuste.
        var dos = new[] { await Pedir(beto, Lunes(0), Lunes(1)).Espera(201), await Pedir(beto, Lunes(2), Lunes(3)).Espera(201) };
        foreach (var solicitud in dos)
        {
            await Resolver(coordinador.Cliente, solicitud.Id(), "aprobar").Espera(200);
        }

        await Ajustar(rh, beto.Id, 1, -12).Espera(201);
        await Ajustar(rh, beto.Id, 2, -4).Espera(201);
        Assert.Equal(new[] { 200, 409 }.AsEnumerable(), await ALaVez(2, n => Resolver(n == 0 ? rh : otraRh, dos[n].Id(), "aprobar")));
        Assert.Equal(3, (await SaldoDe(beto)).GetProperty("por_anio").GetProperty("2").GetInt32());

        // El primer tope de un año.
        var motivo = await CrearMotivo(rh, Unico(), conGoce: true);
        var topes = await ALaVez(
            6, n => Tope(rh, motivo, Anio, new { periodo = "ANUAL", dias_por_periodo = n + 1 }));
        Assert.All(topes, codigo => Assert.Equal(200, codigo));
        Assert.Single((await ListaDeMotivos(rh)).Single(m => m.Id() == motivo).GetProperty("topes").EnumerateArray());
    }

    [Theory(SkipTestWithoutData = true)]
    [MemberData(nameof(Backend.Todos), MemberType = typeof(Backend))]
    public async Task Cancelar_mientras_se_ajusta_o_se_solicita_no_falla(string url)
    {
        using var rh = await Backend.Como(url, Rh);
        var (_, coordinador, ana, _, _, _) = await CrearEquipo(url);
        for (var ronda = 0; ronda < 5; ronda++)
        {
            var solicitud = await Pedir(ana, Lunes(ronda), Lunes(ronda)).Espera(201);
            await Aprobar(solicitud, coordinador.Cliente, rh);
            var martes = Lunes(ronda).AddDays(1);
            var codigos = await ALaVez(7, n => n switch
            {
                0 => Resolver(rh, solicitud.Id(), "cancelar"),
                <= 3 => Ajustar(rh, ana.Id, 2, n % 2 == 0 ? 1 : -1),
                _ => Pedir(ana, martes, martes),
            });
            Assert.Equal([200, 201, 201, 201, 201, 409, 409], codigos);
        }
    }

    [Theory(SkipTestWithoutData = true)]
    [MemberData(nameof(Backend.Todos), MemberType = typeof(Backend))]
    public async Task Los_dias_se_cuentan_con_el_horario_de_la_persona(string url)
    {
        using var rh = await Backend.Como(url, Rh);
        var (_, _, ana, _, _, _) = await CrearEquipo(url);
        var hoy = TimeProvider.System.Hoy();
        var dias = Enumerable.Range(1, 5).Select(
            dia => new { dia, entrada = "08:00", salida = "16:30", minutos_descanso = 30, descanso_cuenta = false });
        var horario = (await rh.Enviar("POST", "horarios/", Json(new { nombre = Unico(), desde = hoy, dias })).Espera(201)).Id();
        Assert.Equal(6, await Semana(0)); // Sin horario, de lunes a sábado.

        var asignacion = (await rh.Enviar("POST", "horarios/asignaciones", Json(new
        {
            id_horario = horario, empleados = new[] { ana.Id }, desde = hoy, motivo = "Ingreso",
        })).Espera(201))[0].Id();
        Assert.Equal(5, await Semana(1));
        var sabado = Lunes(2).AddDays(5);
        var permiso = await CrearMotivo(rh, Unico(), conGoce: true);
        await Pedir(ana, sabado, sabado, motivo: permiso).Rechaza(422, "El rango no incluye ningún día laborable");
        Assert.Equal(0, await Estimado(sabado, sabado));

        var miercoles = Lunes(2).AddDays(2);
        await rh.Enviar(
            "PUT", $"horarios/empleados/{ana.Id}/dias/{miercoles:yyyy-MM-dd}", """{"descansa":true,"motivo":"Trámite"}""").Espera(200);
        Assert.Equal(4, await Semana(2));

        // Al borrar la asignación deja de contar, pero las solicitudes ya creadas conservan sus días.
        await rh.Enviar("DELETE", $"horarios/asignaciones/{asignacion}", """{"motivo":"Se capturó mal"}""").Espera(204);
        Assert.Equal(6, await Semana(3));
        Igual(Saldo(12, 14, apartados: 6 + 5 + 4 + 6), await SaldoDe(ana));

        // El estimado no exige que las fechas se puedan pedir, pero sí un rango válido.
        Assert.Equal(1, await Estimado(new DateOnly(2001, 1, 2), new DateOnly(2001, 1, 2)));
        await ana.Cliente.Enviar("GET", "vacaciones/estimado?desde=2027-06-02&hasta=2027-06-01")
            .Rechaza(422, "La fecha final no puede ser anterior a la inicial");
        await ana.Cliente.Enviar("GET", "vacaciones/estimado?desde=0001-01-01&hasta=9999-12-31")
            .Rechaza(422, "El rango máximo es de 366 días");
        await ana.Cliente.Enviar("GET", "vacaciones/estimado?desde=9999-12-31&hasta=9999-12-31").Espera(200);
        Assert.Equal(["query.desde", "query.hasta"], Campos(await ana.Cliente.Enviar("GET", "vacaciones/estimado?desde=x").Espera(422)));

        // Lo estimado es lo que se descuenta.
        async Task<int> Semana(int numero)
        {
            var (inicio, fin) = (Lunes(numero), Lunes(numero).AddDays(6));
            var estimado = await Estimado(inicio, fin);
            var solicitud = await Pedir(ana, inicio, fin).Espera(201);
            Assert.Equal(estimado, solicitud.GetProperty("dias").GetInt32());
            return estimado;
        }

        async Task<int> Estimado(DateOnly desde, DateOnly hasta) =>
            (await ana.Cliente.Enviar("GET", $"vacaciones/estimado?desde={desde:yyyy-MM-dd}&hasta={hasta:yyyy-MM-dd}").Espera(200))
            .GetProperty("dias").GetInt32();
    }

    private static int Anio => TimeProvider.System.Hoy().Year + 1;

    /// <summary>Primer lunes de junio del próximo año, más esas semanas. Hasta septiembre no hay descansos oficiales.</summary>
    private static DateOnly Lunes(int semanas)
    {
        var junio = new DateOnly(Anio, 6, 1);
        return junio.AddDays((((int)DayOfWeek.Monday - (int)junio.DayOfWeek + 7) % 7) + (7 * semanas));
    }

    private static async Task<DateOnly> DiaLaborableDelPeriodo(HttpClient cliente, DateOnly hoy)
    {
        var dias = Enumerable.Range(-10, 21).Select(hoy.AddDays)
            .Where(d => d.Year == hoy.Year && d.Month <= 6 == hoy.Month <= 6 && d.DayOfWeek is not DayOfWeek.Sunday);
        var descansos = (await cliente.Enviar(
                "GET", $"calendario/?desde={hoy.AddDays(-10):yyyy-MM-dd}&hasta={hoy.AddDays(10):yyyy-MM-dd}").Espera(200))
            .EnumerateArray()
            .Where(fecha => fecha.GetProperty("tipo").GetString() == "DESCANSO_OFICIAL")
            .Select(fecha => DateOnly.Parse(fecha.GetProperty("fecha").GetString()!));
        return dias.Except(descansos).First();
    }

    private static Task<HttpResponseMessage> Pedir(
        Persona quien, DateOnly fecha_inicio, DateOnly fecha_fin, string? comentario = null, Guid? motivo = null) =>
        quien.Cliente.Enviar("POST", Solicitudes, Json(new { fecha_inicio, fecha_fin, comentario, id_motivo = motivo }));

    private static Task<HttpResponseMessage> Resolver(HttpClient cliente, Guid id, string accion, object? datos = null) =>
        cliente.Enviar("POST", $"{Solicitudes}/{id}/{accion}", datos is null ? null : Json(datos));

    private static async Task Aprobar(JsonElement solicitud, params HttpClient[] aprobadores)
    {
        foreach (var aprobador in aprobadores)
        {
            await Resolver(aprobador, solicitud.Id(), "aprobar").Espera(200);
        }
    }

    private static Task<HttpResponseMessage> Ajustar(HttpClient cliente, Guid id_empleado, int anio_servicio, int dias) =>
        cliente.Enviar("POST", "vacaciones/ajustes", Json(new { id_empleado, anio_servicio, dias, motivo = "Carga inicial" }));

    private static async Task<Guid> CrearMotivo(HttpClient rh, string nombre, bool conGoce) =>
        (await rh.Enviar("POST", Motivos, Json(new { nombre, con_goce = conGoce })).Espera(201)).Id();

    private static Task<HttpResponseMessage> Tope(HttpClient rh, Guid motivo, int anio, object tope) =>
        rh.Enviar("PUT", $"{Motivos}/{motivo}/topes/{anio}", Json(tope));

    private static async Task<JsonElement[]> ListaDeMotivos(HttpClient cliente) =>
        [.. (await cliente.Enviar("GET", Motivos).Espera(200)).EnumerateArray()];

    private static async Task<Guid[]> Pendientes(HttpClient cliente) =>
        [.. (await cliente.Enviar("GET", "vacaciones/pendientes").Espera(200)).EnumerateArray().Select(s => s.Id())];

    private static async Task<(Guid[] Ids, int Total)> Listar(HttpClient cliente, string filtro)
    {
        var respuesta = await cliente.Enviar("GET", $"{Solicitudes}?{filtro}");
        var lista = await Task.FromResult(respuesta).Espera(200);
        return ([.. lista.EnumerateArray().Select(s => s.Id())], int.Parse(respuesta.Headers.GetValues("X-Total-Count").Single()));
    }

    private static Task<JsonElement> SaldoDe(Persona persona) => persona.Cliente.Enviar("GET", "vacaciones/saldo").Espera(200);

    /// <summary>De alguien con dos años cumplidos.</summary>
    private static object Saldo(int primero, int segundo, int apartados) => new
    {
        anios_servicio = 2,
        por_anio = new Dictionary<string, int> { ["1"] = primero, ["2"] = segundo },
        apartados,
        disponibles = primero + segundo - apartados,
    };

    private static object Paso(
        int orden, string nivel, string estatus = "PENDIENTE", Guid? id_aprobador = null, string? motivo = null, object? resuelta_en = null) =>
        new { orden, nivel, estatus, id_aprobador, motivo, resuelta_en };

    private static string? Estatus(JsonElement solicitud) => solicitud.GetProperty("estatus").GetString();

    private static async Task<int[]> ALaVez(int veces, Func<int, Task<HttpResponseMessage>> enviar) =>
        [.. (await Task.WhenAll(Enumerable.Range(0, veces).Select(enviar))).Select(r => (int)r.StatusCode).Order()];
}
