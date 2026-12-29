using Certus.Api.Modules.Organizacion.Domain;
using Certus.Api.Shared;

namespace Certus.Api.Modules.Organizacion.Application;

public sealed record OficinaDto(Guid Id, string Nombre, DateTime? Fecha)
{
    public static OficinaDto De(Oficina oficina) => new(oficina.Id, oficina.Nombre, oficina.Fecha?.UtcDateTime);
}

public sealed record DatosOficina(string Nombre);

public sealed class AdministrarOficinas(IRepositorio<Oficina> oficinas, TimeProvider reloj)
{
    public async Task<IEnumerable<OficinaDto>> Listar(CancellationToken cancelacion) =>
        (await oficinas.Listar(cancelacion)).Select(OficinaDto.De);

    public async Task<OficinaDto> Ver(Guid id, CancellationToken cancelacion) =>
        OficinaDto.De(await Buscar(id, cancelacion));

    public async Task<OficinaDto> Crear(DatosOficina datos, CancellationToken cancelacion)
    {
        var oficina = new Oficina(Guid.NewGuid(), datos.Nombre, reloj.GetUtcNow());
        await oficinas.Crear(oficina, cancelacion);
        return OficinaDto.De(oficina);
    }

    public async Task<OficinaDto> Editar(Guid id, DatosOficina datos, CancellationToken cancelacion)
    {
        var editada = await Buscar(id, cancelacion) with { Nombre = datos.Nombre };
        return await oficinas.Actualizar(editada, cancelacion)
            ? OficinaDto.De(editada)
            : throw new OficinaNoEncontradaException(id);
    }

    public async Task Borrar(Guid id, CancellationToken cancelacion)
    {
        if (!await oficinas.Borrar(id, cancelacion))
        {
            throw new OficinaNoEncontradaException(id);
        }
    }

    private async Task<Oficina> Buscar(Guid id, CancellationToken cancelacion) =>
        await oficinas.Buscar(id, cancelacion) ?? throw new OficinaNoEncontradaException(id);
}
