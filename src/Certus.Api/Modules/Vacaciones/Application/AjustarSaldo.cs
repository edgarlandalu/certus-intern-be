using Certus.Api.Modules.Vacaciones.Domain;
using Certus.Api.Shared;

namespace Certus.Api.Modules.Vacaciones.Application;

public sealed record Ajuste(Guid IdEmpleado, int AnioServicio, int Dias, string Motivo);

/// <summary>Corrige el saldo de otra persona, por ejemplo para cargar los días tomados antes de este sistema.</summary>
public sealed class AjustarSaldo(
    ISolicitudes solicitudes,
    IMovimientos movimientos,
    IPlantilla plantilla,
    ConsultarSaldo consultarSaldo,
    ITransacciones transacciones,
    TimeProvider reloj)
{
    public async Task<Saldo> Ejecutar(UsuarioActual usuario, Ajuste ajuste, CancellationToken cancelacion)
    {
        if (ajuste.IdEmpleado == usuario.IdEmpleado)
        {
            throw new AccionNoPermitidaException("Otra persona de RH debe ajustar tu saldo");
        }

        // Fuera del alcance responde lo mismo que si no existiera, para no revelarlo.
        var empleado = await plantilla.Buscar(ajuste.IdEmpleado, cancelacion);
        if (empleado is null || !usuario.Alcanza(empleado.Id, empleado.IdDepartamento))
        {
            throw new SolicitanteNoEncontradoException(ajuste.IdEmpleado);
        }

        if (ajuste.Dias == 0)
        {
            throw new VacacionesInvalidasException("El ajuste no puede ser de 0 días");
        }

        Saldo? ajustado = null;
        await transacciones.Ejecutar(
            async () =>
            {
                await solicitudes.BloquearEmpleado(ajuste.IdEmpleado, cancelacion);
                ExigirDiasDelAnio(await consultarSaldo.Ejecutar(ajuste.IdEmpleado, cancelacion), ajuste);
                var movimiento = new Movimiento(
                    Guid.NewGuid(),
                    ajuste.IdEmpleado,
                    ajuste.AnioServicio,
                    ajuste.Dias,
                    TipoMovimiento.AJUSTE,
                    reloj.GetUtcNow(),
                    Motivo: ajuste.Motivo);
                await movimientos.Agregar([movimiento], cancelacion);
                ajustado = await consultarSaldo.Ejecutar(ajuste.IdEmpleado, cancelacion);
            },
            cancelacion);
        return ajustado!;
    }

    private static void ExigirDiasDelAnio(Saldo saldo, Ajuste ajuste)
    {
        if (ajuste.AnioServicio < 1 || ajuste.AnioServicio > saldo.AniosServicio)
        {
            throw new VacacionesInvalidasException(
                $"El empleado tiene {saldo.AniosServicio} años de servicio cumplidos");
        }

        var restantes = saldo.PorAnio[ajuste.AnioServicio];
        if (restantes + ajuste.Dias < 0)
        {
            throw new VacacionesInvalidasException(
                $"Al año {ajuste.AnioServicio} solo le quedan {restantes} días");
        }
    }
}
