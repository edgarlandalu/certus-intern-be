using Certus.Api.Modules.Perfiles.Domain;
using Certus.Api.Shared;

namespace Certus.Api.Modules.Perfiles.Application;

public sealed record PerfilDto(
    Guid Id,
    string Nombre,
    Guid? IdDepartamento,
    Guid? IdPuesto,
    Guid? IdOficina,
    string? Estatus,
    DateTime? Fecha,
    DateTime? Actualizacion)
{
    public static PerfilDto De(Perfil perfil) => new(
        perfil.Id,
        perfil.Nombre,
        perfil.IdDepartamento,
        perfil.IdPuesto,
        perfil.IdOficina,
        perfil.Estatus,
        perfil.Fecha?.UtcDateTime,
        perfil.Actualizacion?.UtcDateTime);
}

public sealed record DatosPerfil(
    string Nombre,
    Guid? IdDepartamento = null,
    Guid? IdPuesto = null,
    Guid? IdOficina = null,
    string? Estatus = null);

/// <summary>Null significa «no se envió».</summary>
public sealed record CambiosPerfil(
    string? Nombre,
    Campo<Guid?>? IdDepartamento,
    Campo<Guid?>? IdPuesto,
    Campo<Guid?>? IdOficina,
    Campo<string?>? Estatus);

public sealed class AdministrarPerfiles(IRepositorio<Perfil> perfiles, TimeProvider reloj)
{
    public async Task<IEnumerable<PerfilDto>> Listar(CancellationToken cancelacion) =>
        (await perfiles.Listar(cancelacion)).Select(PerfilDto.De);

    public async Task<PerfilDto> Ver(Guid id, CancellationToken cancelacion) =>
        PerfilDto.De(await Buscar(id, cancelacion));

    public async Task<PerfilDto> Crear(DatosPerfil datos, CancellationToken cancelacion)
    {
        var perfil = new Perfil(
            Guid.NewGuid(),
            datos.Nombre,
            datos.IdDepartamento,
            datos.IdPuesto,
            datos.IdOficina,
            datos.Estatus,
            Fecha: reloj.GetUtcNow(),
            Actualizacion: null);
        await perfiles.Crear(perfil, cancelacion);
        return PerfilDto.De(perfil);
    }

    public async Task<PerfilDto> Editar(Guid id, CambiosPerfil cambios, CancellationToken cancelacion)
    {
        var actual = await Buscar(id, cancelacion);
        var editado = actual with
        {
            Nombre = cambios.Nombre ?? actual.Nombre,
            IdDepartamento = cambios.IdDepartamento is { } departamento ? departamento.Valor : actual.IdDepartamento,
            IdPuesto = cambios.IdPuesto is { } puesto ? puesto.Valor : actual.IdPuesto,
            IdOficina = cambios.IdOficina is { } oficina ? oficina.Valor : actual.IdOficina,
            Estatus = cambios.Estatus is { } estatus ? estatus.Valor : actual.Estatus,
            Actualizacion = reloj.GetUtcNow(),
        };
        return await perfiles.Actualizar(editado, cancelacion)
            ? PerfilDto.De(editado)
            : throw new PerfilNoEncontradoException(id);
    }

    public async Task Borrar(Guid id, CancellationToken cancelacion)
    {
        if (!await perfiles.Borrar(id, cancelacion))
        {
            throw new PerfilNoEncontradoException(id);
        }
    }

    private async Task<Perfil> Buscar(Guid id, CancellationToken cancelacion) =>
        await perfiles.Buscar(id, cancelacion) ?? throw new PerfilNoEncontradoException(id);
}
