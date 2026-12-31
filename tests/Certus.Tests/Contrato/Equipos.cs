using Certus.Api.Shared;
using static Certus.Tests.Contrato.Respuestas;

namespace Certus.Tests.Contrato;

public sealed record Persona(HttpClient Cliente, Guid Id);

/// <summary>Soporte, con coordinador y dos empleados, responde al departamento del gerente.</summary>
public sealed record Equipo(
        Persona Gerente, Persona Coordinador, Persona Ana, Persona Beto, Guid Soporte, Guid JefaturaDeSoporte);

/// <summary>Personas nuevas con su jerarquía, para las pruebas de alcance.</summary>
public static class Equipos
{
    public static string Alta(int anios) => $"{TimeProvider.System.Hoy().AddDays(-30).AddYears(-anios):yyyy-MM-dd}T00:00:00Z";

    public static async Task<Equipo> CrearEquipo(string url)
    {
        using var rh = await Backend.Como(url, "gerente.rh");
        var roles = (await rh.Enviar("GET", "roles/").Espera(200)).EnumerateArray()
            .ToDictionary(rol => rol.GetProperty("nombre").GetString()!, rol => rol.Id());
        var ti = (await rh.Enviar("POST", "departamentos/", Json(new { nombre = Unico() })).Espera(201)).Id();
        var soporte = (await rh.Enviar("POST", "departamentos/", Json(new { nombre = Unico() })).Espera(201)).Id();
        var puesto = (await rh.Enviar("POST", "puestos/", Json(new { nombre = Unico(), nivel = 1 })).Espera(201)).Id();

        var gerente = await Contratar("Luis", ti, "GERENTE");
        var coordinador = await Contratar("Carla", soporte, "COORDINADOR");
        await Encargar(ti, gerente, responde: null);
        var jefatura = await Encargar(soporte, coordinador, responde: ti);
        return new Equipo(
            gerente,
            coordinador,
            await Contratar("Ana", soporte, "EMPLEADO"),
            await Contratar("Beto", soporte, "EMPLEADO"),
            soporte,
            jefatura);

        async Task<Persona> Contratar(string nombre, Guid id_departamento, string rol)
        {
            var datos = new { nombre, paterno = "Pérez", estatus = "A", alta = Alta(2), id_departamento, id_puesto = puesto };
            var id = (await rh.Enviar("POST", "empleados/", Json(datos)).Espera(201)).Id();
            var cuenta = await Cuentas.DarAcceso(rh, id, $"{Cuentas.Unica()}@prueba.certus.mx");
            await rh.Enviar("PUT", $"roles/empleados/{id}", Json(new { id_rol = roles[rol] })).Espera(200);
            return new Persona(await Cuentas.Entrar(url, cuenta), id);
        }

        async Task<Guid> Encargar(Guid id_departamento, Persona jefe, Guid? responde) =>
            (await rh.Enviar("POST", "departamentos-jefes/", Json(new
            {
                id_departamento, id_puesto = puesto, id_empleado = jefe.Id, id_departamento_responde = responde,
            })).Espera(201)).Id();
    }
}
