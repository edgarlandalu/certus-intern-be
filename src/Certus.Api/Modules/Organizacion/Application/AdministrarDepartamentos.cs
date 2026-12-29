using Certus.Api.Modules.Organizacion.Domain;
using Certus.Api.Shared;

namespace Certus.Api.Modules.Organizacion.Application;

public sealed record DepartamentoDto(Guid Id, string Nombre, string? Descripcion)
{
    public static DepartamentoDto De(Departamento departamento) =>
        new(departamento.Id, departamento.Nombre, departamento.Descripcion);
}

public sealed record DatosDepartamento(string Nombre, string? Descripcion = null);

/// <summary>Null significa «no se envió».</summary>
public sealed record CambiosDepartamento(string? Nombre, Campo<string?>? Descripcion);

public sealed class AdministrarDepartamentos(IRepositorio<Departamento> departamentos)
{
    public async Task<IEnumerable<DepartamentoDto>> Listar(CancellationToken cancelacion) =>
        (await departamentos.Listar(cancelacion)).Select(DepartamentoDto.De);

    public async Task<DepartamentoDto> Ver(Guid id, CancellationToken cancelacion) =>
        DepartamentoDto.De(await Buscar(id, cancelacion));

    public async Task<DepartamentoDto> Crear(DatosDepartamento datos, CancellationToken cancelacion)
    {
        var departamento = new Departamento(Guid.NewGuid(), datos.Nombre, datos.Descripcion);
        await departamentos.Crear(departamento, cancelacion);
        return DepartamentoDto.De(departamento);
    }

    public async Task<DepartamentoDto> Editar(Guid id, CambiosDepartamento cambios, CancellationToken cancelacion)
    {
        var actual = await Buscar(id, cancelacion);
        var editado = actual with
        {
            Nombre = cambios.Nombre ?? actual.Nombre,
            Descripcion = cambios.Descripcion is { } descripcion ? descripcion.Valor : actual.Descripcion,
        };
        return await departamentos.Actualizar(editado, cancelacion)
            ? DepartamentoDto.De(editado)
            : throw new DepartamentoNoEncontradoException(id);
    }

    public async Task Borrar(Guid id, CancellationToken cancelacion)
    {
        if (!await departamentos.Borrar(id, cancelacion))
        {
            throw new DepartamentoNoEncontradoException(id);
        }
    }

    private async Task<Departamento> Buscar(Guid id, CancellationToken cancelacion) =>
        await departamentos.Buscar(id, cancelacion) ?? throw new DepartamentoNoEncontradoException(id);
}
