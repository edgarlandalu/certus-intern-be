using Certus.Api.Modules.Vacaciones.Domain;
using Certus.Api.Shared;

namespace Certus.Api.Modules.Vacaciones.Application;

public sealed class ConsultarSolicitudes(ISolicitudes solicitudes, IPlantilla plantilla)
{
    /// <summary>Quien no ve todas recibe solo las suyas, aunque pida las de otra persona.</summary>
    public async Task<Listado<Solicitud>> Listar(
        UsuarioActual usuario, FiltroSolicitudes filtro, Pagina pagina, CancellationToken cancelacion)
    {
        if (filtro.Desde > filtro.Hasta)
        {
            throw new VacacionesInvalidasException("La fecha inicial no puede ser posterior a la final");
        }

        if (!usuario.VeTodas)
        {
            if (filtro.IdEmpleado is { } pedido && pedido != usuario.IdEmpleado)
            {
                return new Listado<Solicitud>([], 0);
            }

            filtro = filtro with { IdEmpleado = usuario.IdEmpleado };
        }

        return await solicitudes.Listar(filtro, pagina, cancelacion);
    }

    /// <summary>Las que le toca resolver ahora.</summary>
    public async Task<IReadOnlyList<Solicitud>> PorResolver(UsuarioActual usuario, CancellationToken cancelacion)
    {
        // Todo junto: una consulta por solicitud tardaría segundos.
        var pendientes = await solicitudes.Pendientes(cancelacion);
        var empleados = await plantilla.Buscar([.. pendientes.Select(s => s.IdEmpleado).Distinct()], cancelacion);
        var encargados = await plantilla.Encargados(
            [.. empleados.Values.Select(e => e.IdDepartamento).OfType<Guid>().Distinct()], cancelacion);

        return [.. pendientes.Where(LeToca)];

        bool LeToca(Solicitud solicitud)
        {
            if (solicitud.PasoActual is not { } paso || !empleados.TryGetValue(solicitud.IdEmpleado, out var empleado))
            {
                return false;
            }

            var suyos = empleado.IdDepartamento is { } id ? encargados[id] : [];
            return usuario.PuedeResolver(paso.Nivel, empleado.Id, empleado.IdDepartamento, suyos);
        }
    }
}
