using Certus.Api.Comandos;
using Certus.Api.Modules.Calendario.Domain;
using Certus.Api.Modules.Horarios.Infrastructure;
using Certus.Api.Modules.Roles.Infrastructure;
using Certus.Api.Shared;
using Certus.Tests.Contrato;
using Microsoft.EntityFrameworkCore;
using Xunit;
using static Certus.Tests.Contrato.Respuestas;

namespace Certus.Tests;

/// <summary>Lo borrado no se ve por HTTP, así que se busca en la base.</summary>
public sealed class BorradoLogicoTests : ConBasePropia
{
    [Fact]
    public async Task Lo_borrado_se_conserva_con_quien_cuando_y_por_que()
    {
        Assert.SkipWhen(Servidor is null, "Necesita PRUEBAS_SQL");
        await Ejecutar<Migrar>(comando => comando.Ejecutar(Cancelacion));
        await Ejecutar<SembrarPrueba>(comando => comando.Ejecutar(permitido: true, Cancelacion));
        using var rh = await Entrar("rh@prueba.certus.mx", "Prueba1234");
        using var soporte = await Entrar("soporte@prueba.certus.mx", "Prueba1234");
        var (autor, empleado) = (await Backend.IdEmpleado(rh), await Backend.IdEmpleado(soporte));
        var hoy = TimeProvider.System.Hoy();
        var lunes = hoy.AddDays(8 - (int)hoy.DayOfWeek); // Siempre después de hoy.

        var fecha = (await rh.Enviar(
            "POST", "calendario/", """{"titulo":"Reunión","fecha":"2027-03-10","tipo":"EVENTO_INTERNO"}""").Espera(201)).Id();
        await rh.Enviar("DELETE", $"calendario/{fecha}").Espera(204);
        await Conserva<FechaCalendario>(1);

        // Se puede volver a dar el mismo rol, y solo cuenta el nuevo.
        var rol = $"roles/empleados/{empleado}";
        var asignado = await rh.Enviar("GET", rol).Espera(200);
        await rh.Enviar("DELETE", rol).Espera(204);
        await rh.Enviar("GET", rol).Espera(404);
        await rh.Enviar("PUT", rol, Json(new { id_rol = asignado.Id("id_rol") })).Espera(200);
        Igual(asignado, await rh.Enviar("GET", rol).Espera(200));
        await Conserva<RolEmpleadoModel>(1);

        object[] dias = [new { dia = 1, entrada = "08:00", salida = "16:30", minutos_descanso = 30, descanso_cuenta = false }];
        var horario = (await rh.Enviar("POST", "horarios/", Json(new { nombre = "Lunes", desde = hoy, dias })).Espera(201)).Id();
        await rh.Enviar("PUT", $"horarios/{horario}/dias/{lunes:yyyy-MM-dd}", Json(new { dias })).Espera(200);
        await Conserva<HorarioDiaModel>(0);
        await rh.Enviar("PUT", $"horarios/{horario}/dias/{lunes:yyyy-MM-dd}", Json(new { dias })).Espera(200);
        await Conserva<HorarioDiaModel>(1);

        var asignacion = await Asignar();
        await rh.Enviar("DELETE", $"horarios/asignaciones/{asignacion}", """{"motivo":"Se capturó mal"}""").Espera(204);
        await Asignar();
        await Conserva<AsignacionHorarioModel>(1, "Se capturó mal");

        // Reemplazar un cambio también conserva el anterior, con el motivo del nuevo.
        var dia = $"horarios/empleados/{empleado}/dias/{lunes:yyyy-MM-dd}";
        await rh.Enviar("PUT", dia, """{"descansa":true,"motivo":"Trámite"}""").Espera(200);
        await rh.Enviar("PUT", dia, """{"descansa":true,"motivo":"Cita médica"}""").Espera(200);
        await rh.Enviar("DELETE", dia, """{"motivo":"Ya no hace falta"}""").Espera(204);
        await Conserva<CambioHorarioModel>(2, "Cita médica", "Ya no hace falta");

        // Lo borrado es parte de su historial.
        await rh.Enviar("DELETE", $"empleados/{empleado}").Espera(409);

        // Revertir la migración no devuelve lo borrado.
        await EnBase(async db =>
        {
            await db.Database.MigrateAsync("Horarios", Cancelacion);
            Assert.Equal(1, await db.Database.SqlQuery<int>(
                $"SELECT COUNT(*) AS Value FROM roles_empleados WHERE id_empleado = {empleado}").SingleAsync(Cancelacion));
        });

        async Task<Guid> Asignar() =>
            (await rh.Enviar("POST", "horarios/asignaciones", Json(new
            {
                id_horario = horario, empleados = new[] { empleado }, desde = hoy, motivo = "Ingreso",
            })).Espera(201))[0].Id();

        Task Conserva<T>(int cantidad, params string[] motivos) where T : class => EnBase(async db =>
        {
            var borrados = db.Set<T>().IgnoreQueryFilters().Where(fila => !EF.Property<bool>(fila, "Estatus"));
            var rastros = await borrados
                .Select(fila => new
                {
                    Autor = EF.Property<Guid?>(fila, "IdBorradoPor"), Fecha = EF.Property<DateTimeOffset?>(fila, "BorradoEn"),
                })
                .ToListAsync(Cancelacion);
            Assert.Equal(cantidad, rastros.Count);
            Assert.All(rastros, rastro => Assert.Equal((autor, true), (rastro.Autor, rastro.Fecha is not null)));
            if (motivos.Length > 0)
            {
                Assert.Equal(motivos, await borrados.Select(fila => EF.Property<string?>(fila, "MotivoBorrado"))
                    .OrderBy(motivo => motivo).ToListAsync(Cancelacion));
            }
        });
    }
}
