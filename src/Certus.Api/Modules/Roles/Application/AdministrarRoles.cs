using Certus.Api.Modules.Roles.Domain;
using Certus.Api.Shared;

namespace Certus.Api.Modules.Roles.Application;

/// <param name="IdAutor">Empleado que hace el cambio.</param>
public sealed record AutorDeCambio(Guid IdAutor, DateTimeOffset Fecha);

/// <summary>Solo muestra los roles activos. Cada cambio deja una fila en el historial.</summary>
public interface ICatalogoRoles
{
    Task<IReadOnlyList<Rol>> Listar(CancellationToken cancelacion);

    Task<Rol?> Buscar(Guid id, CancellationToken cancelacion);

    /// <summary>Dentro de una transacción, nadie más cambia, asigna ni da de baja el rol hasta que termine.</summary>
    Task<Rol?> BuscarBloqueado(Guid id, CancellationToken cancelacion);

    /// <exception cref="RolRepetidoException">Otro rol, activo o dado de baja, tiene ese nombre.</exception>
    Task Crear(Rol rol, AutorDeCambio autor, CancellationToken cancelacion);

    /// <inheritdoc cref="Crear"/>
    Task Guardar(Rol rol, AutorDeCambio autor, CancellationToken cancelacion);

    Task DarDeBaja(Rol rol, AutorDeCambio autor, CancellationToken cancelacion);

    Task<bool> EstaAsignado(Guid id, CancellationToken cancelacion);
}

public sealed class AdministrarRoles(ICatalogoRoles catalogo, ITransacciones transacciones, TimeProvider reloj)
{
    public async Task<IReadOnlyList<RolDto>> Listar(CancellationToken cancelacion) =>
    [
        .. (await catalogo.Listar(cancelacion)).Select(rol => new RolDto(rol.Id, rol.Nombre, rol.Base, rol.EsOriginal)),
    ];

    public async Task<IReadOnlyList<PermisosRolDto>> ListarPermisos(CancellationToken cancelacion) =>
        [.. (await catalogo.Listar(cancelacion)).Select(PermisosRolDto.De)];

    /// <param name="permisos">Null usa los iniciales del rol base.</param>
    public async Task<PermisosRolDto> Crear(
        string nombre, NombreRol rolBase, IReadOnlySet<string>? permisos, Guid idAutor, CancellationToken cancelacion)
    {
        if (rolBase == NombreRol.RH)
        {
            throw new RolBaseInvalidoException();
        }

        var rol = new Rol(Guid.NewGuid(), nombre, rolBase, permisos ?? Permiso.Iniciales(rolBase));
        Permiso.ExigirFijos(rolBase, rol.Permisos);
        await catalogo.Crear(rol, Autor(idAutor), cancelacion);
        return PermisosRolDto.De(rol);
    }

    public Task<PermisosRolDto> Renombrar(Guid id, string nombre, Guid idAutor, CancellationToken cancelacion) =>
        Cambiar(id, idAutor, rol => NoOriginal(rol) with { Nombre = nombre }, cancelacion);

    public Task<PermisosRolDto> EditarPermisos(
        Guid id, IReadOnlySet<string> permisos, Guid idAutor, CancellationToken cancelacion) =>
        Cambiar(
            id,
            idAutor,
            rol =>
            {
                Permiso.ExigirFijos(rol.Base, permisos);
                return rol with { Permisos = permisos };
            },
            cancelacion);

    public Task DarDeBaja(Guid id, Guid idAutor, CancellationToken cancelacion) =>
        transacciones.Ejecutar(
            async () =>
            {
                var rol = NoOriginal(await catalogo.ExigirBloqueado(id, cancelacion));
                if (await catalogo.EstaAsignado(id, cancelacion))
                {
                    throw new RolEnUsoException();
                }

                await catalogo.DarDeBaja(rol, Autor(idAutor), cancelacion);
            },
            cancelacion);

    private async Task<PermisosRolDto> Cambiar(
        Guid id, Guid idAutor, Func<Rol, Rol> cambio, CancellationToken cancelacion)
    {
        PermisosRolDto? cambiado = null;
        await transacciones.Ejecutar(
            async () =>
            {
                var rol = cambio(await catalogo.ExigirBloqueado(id, cancelacion));
                await catalogo.Guardar(rol, Autor(idAutor), cancelacion);
                cambiado = PermisosRolDto.De(rol);
            },
            cancelacion);
        return cambiado!;
    }

    // Se toma con el rol ya bloqueado: la fecha más reciente decide qué permisos rigen.
    private AutorDeCambio Autor(Guid idAutor) => new(idAutor, reloj.GetUtcNow());

    private static Rol NoOriginal(Rol rol) => rol.EsOriginal ? throw new RolOriginalException() : rol;
}

public static class RolExistente
{
    public static async Task<Rol> ExigirBloqueado(
        this ICatalogoRoles catalogo, Guid id, CancellationToken cancelacion) =>
        await catalogo.BuscarBloqueado(id, cancelacion) ?? throw new RolNoEncontradoException(id);
}
