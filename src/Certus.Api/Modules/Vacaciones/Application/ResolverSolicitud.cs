using Certus.Api.Modules.Vacaciones.Domain;
using Certus.Api.Shared;

namespace Certus.Api.Modules.Vacaciones.Application;

/// <summary>Aprueba o rechaza el paso en turno.</summary>
public sealed class ResolverSolicitud(
    ISolicitudes solicitudes,
    IMovimientos movimientos,
    IPlantilla plantilla,
    ConsultarSaldo consultarSaldo,
    ITransacciones transacciones,
    TimeProvider reloj)
{
    public async Task<Solicitud> Aprobar(UsuarioActual usuario, Guid id, CancellationToken cancelacion)
    {
        var solicitud = await EnTurno(usuario, id, cancelacion);
        var ahora = reloj.GetUtcNow();
        var aprobada = solicitud.Aprobar(usuario.IdEmpleado, ahora);
        await transacciones.Ejecutar(
            async () =>
            {
                if (aprobada is { Estatus: EstatusSolicitud.APROBADA, EsPermiso: false })
                {
                    await Descontar(aprobada, ahora, cancelacion);
                }

                await solicitudes.GuardarCambio(solicitud, aprobada, cancelacion);
            },
            cancelacion);
        return aprobada;
    }

    public async Task<Solicitud> Rechazar(
        UsuarioActual usuario, Guid id, string motivo, CancellationToken cancelacion)
    {
        var solicitud = await EnTurno(usuario, id, cancelacion);
        var rechazada = solicitud.Rechazar(usuario.IdEmpleado, motivo, reloj.GetUtcNow());
        await transacciones.Ejecutar(
            () => solicitudes.GuardarCambio(solicitud, rechazada, cancelacion), cancelacion);
        return rechazada;
    }

    private async Task<Solicitud> EnTurno(UsuarioActual usuario, Guid id, CancellationToken cancelacion)
    {
        var solicitud = await solicitudes.Buscar(id, cancelacion) ?? throw new SolicitudNoEncontradaException(id);
        var paso = solicitud.PasoActual ?? throw new SolicitudNoDisponibleException();
        var idDepartamento = (await plantilla.Buscar(solicitud.IdEmpleado, cancelacion))?.IdDepartamento;
        var encargados = await plantilla.EncargadosDe(idDepartamento, cancelacion);
        return usuario.PuedeResolver(paso.Nivel, solicitud.IdEmpleado, idDepartamento, encargados)
            ? solicitud
            : throw new AccionNoPermitidaException("No te corresponde resolver el paso actual de la solicitud");
    }

    /// <summary>Vuelve a revisar el saldo: RH pudo ajustarlo mientras la solicitud esperaba.</summary>
    private async Task Descontar(Solicitud solicitud, DateTimeOffset ahora, CancellationToken cancelacion)
    {
        await solicitudes.BloquearEmpleado(solicitud.IdEmpleado, cancelacion);
        var saldo = await consultarSaldo.Ejecutar(solicitud.IdEmpleado, cancelacion);
        var disfrutes = saldo.Repartir(solicitud.Dias).Select(parte => new Movimiento(
            Guid.NewGuid(),
            solicitud.IdEmpleado,
            parte.Anio,
            -parte.Dias,
            TipoMovimiento.DISFRUTE,
            ahora,
            solicitud.Id));
        await movimientos.Agregar(disfrutes, cancelacion);
    }
}
