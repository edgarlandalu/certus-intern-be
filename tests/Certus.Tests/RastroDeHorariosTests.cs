using Certus.Api.Comandos;
using Certus.Api.Modules.Auditoria.Domain;
using Certus.Api.Shared;
using Certus.Tests.Contrato;
using Microsoft.EntityFrameworkCore;
using Xunit;
using static Certus.Tests.Contrato.Respuestas;

namespace Certus.Tests;

/// <summary>Con base propia: revisa la auditoría y crea personas de RH, que alterarían otras pruebas.</summary>
public sealed class RastroDeHorariosTests : ConBasePropia
{
    [Fact]
    public async Task Queda_quien_asigno_o_borro_un_horario_y_no_se_le_puede_eliminar()
    {
        Assert.SkipWhen(Servidor is null, "Necesita PRUEBAS_SQL");
        await Ejecutar<Migrar>(comando => comando.Ejecutar(Cancelacion));
        await Ejecutar<SembrarPrueba>(comando => comando.Ejecutar(permitido: true, Cancelacion));
        using var rh = await Entrar("rh@prueba.certus.mx", "Prueba1234");
        var rolRh = (await rh.Enviar("GET", "roles/me").Espera(200)).Id("id_rol");
        var (asigna, borra, sinCambios) = (await OtraDeRh(), await OtraDeRh(), await OtraDeRh());
        var persona = (await rh.Enviar("POST", "empleados/", """{"estatus":"A"}""").Espera(201)).Id();
        var hoy = TimeProvider.System.Hoy();
        object[] dias = [new { dia = 1, entrada = "08:00", salida = "16:30", minutos_descanso = 30, descanso_cuenta = false }];
        var horario = (await rh.Enviar("POST", "horarios/", Json(new { nombre = "Lunes", desde = hoy, dias })).Espera(201)).Id();

        using var clienteAsigna = await Entrar(asigna.Email, "Prueba1234");
        using var clienteBorra = await Entrar(borra.Email, "Prueba1234");
        var asignacion = (await clienteAsigna.Enviar("POST", "horarios/asignaciones", Json(new
        {
            id_horario = horario, empleados = new[] { persona }, desde = hoy, motivo = "Texto privado",
        })).Espera(201))[0].Id();
        await clienteBorra.Enviar(
            "DELETE", $"horarios/asignaciones/{asignacion}", """{"motivo":"Texto privado"}""").Espera(204);

        await rh.Enviar("DELETE", $"empleados/{asigna.IdEmpleado}").Espera(409);
        await rh.Enviar("DELETE", $"empleados/{borra.IdEmpleado}").Espera(409);
        await rh.Enviar("DELETE", $"empleados/{sinCambios.IdEmpleado}").Espera(204);

        await EnBase(async db =>
        {
            var rastros = await db.Set<RegistroAuditoria>()
                .Where(r => r.Accion == Accion.HorarioAsignar).OrderBy(r => r.Fecha).ToListAsync(Cancelacion);
            Assert.Equal([asigna.Id, borra.Id], rastros.Select(r => r.IdAutor!.Value));
            Assert.All(rastros, r => Assert.Equal(persona.ToString(), r.Registro));
            Assert.Equal(["desde", "empleados", "id_horario", "motivo"], rastros[0].Campos.Order());
            Assert.Equal(["motivo"], rastros[1].Campos);
        });

        async Task<Cuentas.Cuenta> OtraDeRh()
        {
            var cuenta = await Cuentas.CrearCuenta(rh);
            await rh.Enviar("PUT", $"roles/empleados/{cuenta.IdEmpleado}", Json(new { id_rol = rolRh })).Espera(200);
            return cuenta;
        }
    }
}
