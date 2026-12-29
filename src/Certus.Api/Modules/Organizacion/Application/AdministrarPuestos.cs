using Certus.Api.Modules.Organizacion.Domain;
using Certus.Api.Shared;

namespace Certus.Api.Modules.Organizacion.Application;

public sealed record PuestoDto(Guid Id, string Nombre, int Nivel, string? Descripcion)
{
    public static PuestoDto De(Puesto puesto) => new(puesto.Id, puesto.Nombre, puesto.Nivel, puesto.Descripcion);
}

public sealed record DatosPuesto(string Nombre, int Nivel, string? Descripcion = null);

/// <summary>Null significa «no se envió».</summary>
public sealed record CambiosPuesto(string? Nombre, int? Nivel, Campo<string?>? Descripcion);

public sealed class AdministrarPuestos(IRepositorio<Puesto> puestos)
{
    public async Task<IEnumerable<PuestoDto>> Listar(CancellationToken cancelacion) =>
        (await puestos.Listar(cancelacion)).Select(PuestoDto.De);

    public async Task<PuestoDto> Ver(Guid id, CancellationToken cancelacion) =>
        PuestoDto.De(await Buscar(id, cancelacion));

    public async Task<PuestoDto> Crear(DatosPuesto datos, CancellationToken cancelacion)
    {
        var puesto = new Puesto(Guid.NewGuid(), datos.Nombre, datos.Nivel, datos.Descripcion);
        await puestos.Crear(puesto, cancelacion);
        return PuestoDto.De(puesto);
    }

    public async Task<PuestoDto> Editar(Guid id, CambiosPuesto cambios, CancellationToken cancelacion)
    {
        var actual = await Buscar(id, cancelacion);
        var editado = actual with
        {
            Nombre = cambios.Nombre ?? actual.Nombre,
            Nivel = cambios.Nivel ?? actual.Nivel,
            Descripcion = cambios.Descripcion is { } descripcion ? descripcion.Valor : actual.Descripcion,
        };
        return await puestos.Actualizar(editado, cancelacion)
            ? PuestoDto.De(editado)
            : throw new PuestoNoEncontradoException(id);
    }

    public async Task Borrar(Guid id, CancellationToken cancelacion)
    {
        if (!await puestos.Borrar(id, cancelacion))
        {
            throw new PuestoNoEncontradoException(id);
        }
    }

    private async Task<Puesto> Buscar(Guid id, CancellationToken cancelacion) =>
        await puestos.Buscar(id, cancelacion) ?? throw new PuestoNoEncontradoException(id);
}
