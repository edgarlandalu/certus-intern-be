using Certus.Api.Modules.Vacaciones.Domain;
using Certus.Api.Shared;

namespace Certus.Api.Modules.Vacaciones.Application;

public sealed class ConsultarSaldo(
    IPlantilla plantilla, IMovimientos movimientos, ISolicitudes solicitudes, TimeProvider reloj)
{
    public async Task<Saldo> Ejecutar(Guid idEmpleado, CancellationToken cancelacion)
    {
        var empleado = await plantilla.Buscar(idEmpleado, cancelacion)
            ?? throw new SolicitanteNoEncontradoException(idEmpleado);
        return Saldo.Calcular(
            ExigirAlta(empleado),
            reloj.Hoy(),
            await movimientos.DeEmpleado(idEmpleado, cancelacion),
            await solicitudes.DeEmpleado(idEmpleado, cancelacion));
    }

    public static DateOnly ExigirAlta(EmpleadoDeVacaciones empleado) =>
        empleado.Alta ?? throw new DatosIncompletosException(
            "El empleado no tiene fecha de alta; RH debe registrarla");
}
