using Certus.Api.Modules.Vacaciones.Domain;
using Certus.Api.Shared;

namespace Certus.Api.Modules.Vacaciones.Application;

/// <summary>
/// La cancela quien la pidió mientras está pendiente; ya aprobada, otra persona con el permiso y con el solicitante en
/// su alcance, y se devuelven los días.
/// </summary>
public sealed class CancelarSolicitud(
    ISolicitudes solicitudes,
    IMovimientos movimientos,
    IPlantilla plantilla,
    ITransacciones transacciones,
    TimeProvider reloj)
{
    public async Task<Solicitud> Ejecutar(UsuarioActual usuario, Guid id, CancellationToken cancelacion)
    {
        var solicitud = await solicitudes.Buscar(id, cancelacion) ?? throw new SolicitudNoEncontradaException(id);
        await ExigirQuePuedaCancelar(usuario, solicitud, cancelacion);
        var cancelada = solicitud.Cancelar();
        var ahora = reloj.GetUtcNow();
        await transacciones.Ejecutar(
            async () =>
            {
                // Primero el empleado, como al solicitar y ajustar: en otro orden se esperarían entre sí.
                await solicitudes.BloquearEmpleado(solicitud.IdEmpleado, cancelacion);
                await solicitudes.GuardarCambio(solicitud, cancelada, cancelacion);
                var suyos = (await movimientos.DeEmpleado(solicitud.IdEmpleado, cancelacion))
                    .Where(movimiento => movimiento.IdSolicitud == solicitud.Id);
                await movimientos.Agregar(suyos.Select(movimiento => movimiento.Devolver(ahora)), cancelacion);
            },
            cancelacion);
        return cancelada;
    }

    private async Task ExigirQuePuedaCancelar(
        UsuarioActual usuario, Solicitud solicitud, CancellationToken cancelacion)
    {
        if (solicitud.IdEmpleado == usuario.IdEmpleado)
        {
            if (solicitud.Estatus is EstatusSolicitud.APROBADA)
            {
                throw new AccionNoPermitidaException("Otra persona de RH debe cancelar una solicitud aprobada");
            }

            return;
        }

        if (!usuario.CancelaAprobadas)
        {
            throw new AccionNoPermitidaException("Solo puedes cancelar tus propias solicitudes");
        }

        var empleado = await plantilla.Buscar(solicitud.IdEmpleado, cancelacion);
        if (!usuario.Alcanza(solicitud.IdEmpleado, empleado?.IdDepartamento))
        {
            throw new AccionNoPermitidaException("El solicitante no pertenece a tu área");
        }

        if (solicitud.Estatus is EstatusSolicitud.PENDIENTE)
        {
            throw new AccionNoPermitidaException("Solo el solicitante cancela una solicitud pendiente");
        }
    }
}
