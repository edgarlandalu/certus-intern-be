using Certus.Api.Core;
using Certus.Api.Modules.Auditoria.Domain;
using Certus.Api.Modules.Auditoria.Presentation;
using Certus.Api.Modules.Auth.Presentation;
using Certus.Api.Modules.Roles.Domain;
using Certus.Api.Modules.Roles.Presentation;
using Certus.Api.Modules.Vacaciones.Application;
using Certus.Api.Modules.Vacaciones.Domain;
using Certus.Api.Modules.Vacaciones.Infrastructure;
using Certus.Api.Shared;

namespace Certus.Api.Modules.Vacaciones.Presentation;

/// <summary>Quien hace la petición. Se obtiene antes de leer los datos: sin un rol, responde 403.</summary>
public sealed class Solicitante(IUsuarios usuarios, IHttpContextAccessor http)
{
    public Task<UsuarioActual> Obtener(CancellationToken cancelacion) =>
        usuarios.Buscar(http.HttpContext!.User.IdUsuario(), cancelacion);
}

public static class VacacionesEndpoints
{
    public static void AddVacaciones(this IServiceCollection servicios)
    {
        servicios.AddScoped<ISolicitudes, Solicitudes>();
        servicios.AddScoped<IMovimientos, Movimientos>();
        servicios.AddScoped<IMotivosPermiso, MotivosPermiso>();
        servicios.AddScoped<IPlantilla, Plantilla>();
        servicios.AddScoped<IDescansos, Descansos>();
        servicios.AddScoped<IHorariosDePersonas, HorariosDePersonas>();
        servicios.AddScoped<IUsuarios, Infrastructure.Usuarios>();
        servicios.AddScoped<ConsultarSaldo>();
        servicios.AddScoped<AjustarSaldo>();
        servicios.AddScoped<ConsultarSolicitudes>();
        servicios.AddScoped<DetallarSolicitudes>();
        servicios.AddScoped<ContarDias>();
        servicios.AddScoped<Solicitar>();
        servicios.AddScoped<ResolverSolicitud>();
        servicios.AddScoped<CancelarSolicitud>();
        servicios.AddScoped<ConsultarMotivos>();
        servicios.AddScoped<AdministrarMotivos>();
        servicios.AddScoped<Solicitante>();
    }

    public static void MapVacaciones(this WebApplication app)
    {
        var vacaciones = app.MapRecurso("/api/v1/vacaciones", "Vacaciones");
        MapSaldo(vacaciones);
        MapConsultas(vacaciones);
        MapAcciones(vacaciones);
        vacaciones.MapMotivos();
    }

    private static void MapSaldo(RouteGroupBuilder vacaciones)
    {
        vacaciones.MapGet("/saldo", async (
                Solicitante solicitante, ConsultarSaldo consultar, CancellationToken cancelacion) =>
            {
                var usuario = await solicitante.Obtener(cancelacion);
                return SaldoDto.De(await consultar.Ejecutar(usuario.IdEmpleado, cancelacion));
            })
            .WithSummary("Mi saldo de vacaciones")
            .ProducesErrores(403);

        vacaciones.MapGet("/estimado", async (
                string? desde,
                string? hasta,
                Solicitante solicitante,
                ContarDias contar,
                CancellationToken cancelacion) =>
            {
                var usuario = await solicitante.Obtener(cancelacion);
                var periodo = VacacionesEntrada.LeerPeriodo(desde, hasta);
                return new EstimadoDto(await contar.Ejecutar(usuario.IdEmpleado, periodo, cancelacion));
            })
            .WithSummary("Días que me costaría un periodo")
            .WithDescription(
                "El mismo conteo que al solicitar, con mi horario y sin descansos oficiales; también para un permiso. "
                + "Es 0 si no trabajo ninguno de esos días. No revisa el saldo, los topes ni si las fechas ya pasaron.")
            .ProducesErrores(403);

        vacaciones.MapPost("/ajustes", async (
                HttpRequest peticion,
                Solicitante solicitante,
                AjustarSaldo ajustar,
                Auditar auditar,
                CancellationToken cancelacion) =>
            {
                var usuario = await solicitante.Obtener(cancelacion);
                var ajuste = await VacacionesEntrada.LeerAjuste(peticion, cancelacion);
                var saldo = await ajustar.Ejecutar(usuario, ajuste, cancelacion);
                await auditar.Registrar(Accion.SaldoAjustar, ajuste.IdEmpleado);
                return Results.Json(SaldoDto.De(saldo), statusCode: 201);
            })
            .RequierePermiso(Permiso.VacacionesAjustarSaldo)
            .WithSummary("Ajustar el saldo de otro empleado")
            .WithDescription("Un empleado fuera de tu área responde 404, como si no existiera.")
            .DocumentaCuerpo<AjustarSaldoRequest>()
            .Produces<SaldoDto>(201)
            .ProducesErrores(403, 404);
    }

    private static void MapConsultas(RouteGroupBuilder vacaciones)
    {
        vacaciones.MapGet("/solicitudes", async (
                string? limit,
                string? offset,
                string? estatus,
                string? desde,
                string? hasta,
                string? id_empleado,
                string? buscar,
                string? tipo,
                HttpResponse respuesta,
                Solicitante solicitante,
                ConsultarSolicitudes consultar,
                DetallarSolicitudes detallar,
                CancellationToken cancelacion) =>
            {
                var usuario = await solicitante.Obtener(cancelacion);
                var (filtro, pagina) = VacacionesEntrada.LeerFiltro(
                    limit, offset, estatus, desde, hasta, id_empleado, buscar, tipo);
                var (solicitudes, total) = await consultar.Listar(usuario, filtro, pagina, cancelacion);
                respuesta.Headers[Cors.Total] = total.ToString();
                return await detallar.Ejecutar(solicitudes, cancelacion);
            })
            .WithSummary("Mis solicitudes (RH ve todas)")
            .WithDescription(
                "Con `desde` y `hasta`, las que tocan ese periodo aunque empiecen antes o terminen después. `buscar` toma "
                + "palabras del nombre completo, sin distinguir acentos. Quien no ve todas recibe una lista vacía si pide "
                + "las de otra persona. `X-Total-Count` trae el total de todas las páginas.")
            .ProducesErrores(403);

        vacaciones.MapGet("/pendientes", async (
                Solicitante solicitante,
                ConsultarSolicitudes consultar,
                DetallarSolicitudes detallar,
                CancellationToken cancelacion) =>
            {
                var usuario = await solicitante.Obtener(cancelacion);
                return await detallar.Ejecutar(await consultar.PorResolver(usuario, cancelacion), cancelacion);
            })
            .WithSummary("Solicitudes que me toca aprobar")
            .ProducesErrores(403);
    }

    private static void MapAcciones(RouteGroupBuilder vacaciones)
    {
        vacaciones.MapPost("/solicitudes", async (
                HttpRequest peticion,
                Solicitante solicitante,
                Solicitar solicitar,
                DetallarSolicitudes detallar,
                CancellationToken cancelacion) =>
            {
                var usuario = await solicitante.Obtener(cancelacion);
                var datos = await VacacionesEntrada.LeerSolicitud(peticion, cancelacion);
                var solicitud = await solicitar.Ejecutar(usuario, datos, cancelacion);
                return Results.Json(await detallar.Ejecutar(solicitud, cancelacion), statusCode: 201);
            })
            .WithSummary("Solicitar vacaciones o un permiso")
            .WithDescription(
                "Cuenta los días que trabaja la persona, sin descansos oficiales, y crea la ruta de aprobación. Sin horario, "
                + "cuenta de lunes a sábado. Con `id_motivo` es un permiso: no usa el saldo, sino los días que permite "
                + "el motivo.")
            .DocumentaCuerpo<SolicitarRequest>()
            .Produces<SolicitudDto>(201)
            .ProducesErrores(403, 404, 409);

        vacaciones.MapPost("/solicitudes/{id_solicitud}/aprobar", async (
                string id_solicitud,
                Solicitante solicitante,
                ResolverSolicitud resolver,
                DetallarSolicitudes detallar,
                CancellationToken cancelacion) =>
            {
                var usuario = await solicitante.Obtener(cancelacion);
                var id = Entrada.IdDeRuta("id_solicitud", id_solicitud);
                return await detallar.Ejecutar(await resolver.Aprobar(usuario, id, cancelacion), cancelacion);
            })
            .WithSummary("Aprobar el paso en turno")
            .ProducesErrores(403, 404, 409);

        vacaciones.MapPost("/solicitudes/{id_solicitud}/rechazar", async (
                string id_solicitud,
                HttpRequest peticion,
                Solicitante solicitante,
                ResolverSolicitud resolver,
                DetallarSolicitudes detallar,
                CancellationToken cancelacion) =>
            {
                var usuario = await solicitante.Obtener(cancelacion);
                var id = Entrada.IdDeRuta("id_solicitud", id_solicitud);
                var motivo = await VacacionesEntrada.LeerRechazo(peticion, cancelacion);
                return await detallar.Ejecutar(await resolver.Rechazar(usuario, id, motivo, cancelacion), cancelacion);
            })
            .WithSummary("Rechazar el paso en turno y terminar la solicitud")
            .DocumentaCuerpo<RechazarRequest>()
            .ProducesErrores(403, 404, 409);

        vacaciones.MapPost("/solicitudes/{id_solicitud}/cancelar", async (
                string id_solicitud,
                Solicitante solicitante,
                CancelarSolicitud cancelar,
                DetallarSolicitudes detallar,
                CancellationToken cancelacion) =>
            {
                var usuario = await solicitante.Obtener(cancelacion);
                var id = Entrada.IdDeRuta("id_solicitud", id_solicitud);
                return await detallar.Ejecutar(await cancelar.Ejecutar(usuario, id, cancelacion), cancelacion);
            })
            .WithSummary("Cancelar una solicitud")
            .WithDescription(
                "La cancela quien la pidió, mientras esté pendiente; ya aprobada, otra persona con permiso y con el "
                + "solicitante en su área, y se devuelven los días.")
            .ProducesErrores(403, 404, 409);
    }
}
