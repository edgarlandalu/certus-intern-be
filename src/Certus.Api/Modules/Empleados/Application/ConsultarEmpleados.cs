using Certus.Api.Modules.Empleados.Domain;
using Certus.Api.Shared;

namespace Certus.Api.Modules.Empleados.Application;

public sealed class ConsultarEmpleados(IEmpleados empleados)
{
    public async Task<Listado<EmpleadoDto>> Listar(
        AlcanceEmpleados alcance, FiltroEmpleados filtro, Pagina pagina, CancellationToken cancelacion)
    {
        var (registros, total) = await empleados.Listar(alcance, filtro, pagina, cancelacion);
        return new Listado<EmpleadoDto>([.. registros.Select(e => EmpleadoDto.De(e, alcance))], total);
    }

    public async Task<EmpleadoDto> Ver(Guid id, AlcanceEmpleados alcance, CancellationToken cancelacion) =>
        EmpleadoDto.De(await empleados.BuscarVisible(id, alcance, cancelacion), alcance);
}

public static class EmpleadoVisible
{
    public static async Task<Empleado> BuscarVisible(
        this IEmpleados empleados, Guid id, AlcanceEmpleados alcance, CancellationToken cancelacion) =>
        await empleados.Buscar(id, cancelacion) is { } empleado && alcance.Ve(id, empleado.IdDepartamento)
            ? empleado
            : throw new EmpleadoNoEncontradoException(id);
}
