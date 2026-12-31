using System.Security.Claims;
using Certus.Api.Core;
using Certus.Api.Modules.Auth.Presentation;
using Certus.Api.Modules.Horarios.Application;
using Certus.Api.Shared;

namespace Certus.Api.Modules.Horarios.Presentation;

/// <summary>Sin un permiso propio: cada quien ve lo de su alcance.</summary>
public static class ConsultasEndpoints
{
    public static void MapConsultas(this RouteGroupBuilder horarios)
    {
        horarios.MapGet("/semana", async (
                string? desde,
                string? id_departamento,
                string? limit,
                string? offset,
                HttpResponse respuesta,
                ClaimsPrincipal usuario,
                ConsultarHorarios consultar,
                CancellationToken cancelacion) =>
            {
                var entrada = Entrada.DeParametros();
                var fecha = entrada.ParametroFecha("desde", desde);
                var departamento = entrada.ParametroIdOpcional("id_departamento", id_departamento);
                var pagina = entrada.ParametrosDePagina(limit, offset);
                entrada.Validar();
                var (personas, total) = await consultar.Semana(
                    usuario.IdUsuario(), fecha, departamento, pagina, cancelacion);
                respuesta.Headers[Cors.Total] = total.ToString();
                return personas;
            })
            .WithSummary("Semana de las personas activas de tu alcance")
            .WithDescription(
                "De lunes a domingo, la semana que incluye `desde`. RH ve a todos; Gerente y Coordinador, a los de los "
                + "departamentos a su cargo y a sí mismos; los demás, solo la suya. `limit` va de 1 a 100. "
                + "`X-Total-Count` trae el total de todas las páginas.")
            .ProducesErrores(403);

        horarios.MapGet("/empleados/{id_empleado}", async (
                string id_empleado,
                string? desde,
                string? hasta,
                ClaimsPrincipal usuario,
                ConsultarHorarios consultar,
                CancellationToken cancelacion) =>
            {
                var entrada = Entrada.DeParametros();
                var id = entrada.ParametroId("id_empleado", id_empleado);
                var (inicio, fin) = (entrada.ParametroFecha("desde", desde), entrada.ParametroFecha("hasta", hasta));
                entrada.Validar();
                return await consultar.DePersona(usuario.IdUsuario(), id, inicio, fin, cancelacion);
            })
            .WithSummary("Horario de una persona de tu alcance, día por día")
            .WithDescription(
                "Entre `desde` y `hasta` (AAAA-MM-DD, inclusive, máximo 62 días). `ausencia` indica vacaciones o un "
                + "permiso aprobados, sin el motivo.")
            .ProducesErrores(403, 404);

        horarios.MapGet("/empleados/{id_empleado}/asignaciones", (
                string id_empleado,
                ClaimsPrincipal usuario,
                ConsultarHorarios consultar,
                CancellationToken cancelacion) =>
                consultar.Asignaciones(usuario.IdUsuario(), Entrada.IdDeRuta("id_empleado", id_empleado), cancelacion))
            .WithSummary("Asignaciones de una persona de tu alcance, de la más reciente a la más antigua")
            .WithDescription("No incluye las borradas.")
            .ProducesErrores(403, 404);
    }
}
