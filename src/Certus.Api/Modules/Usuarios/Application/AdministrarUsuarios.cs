using Certus.Api.Modules.Usuarios.Domain;
using Certus.Api.Shared;

namespace Certus.Api.Modules.Usuarios.Application;

public sealed record UsuarioDto(Guid Id, string Email, Guid? IdEmpleado)
{
    public static UsuarioDto De(Usuario usuario) => new(usuario.Id, usuario.Email, usuario.IdEmpleado);
}

/// <summary>Lo que necesita de roles quien borra cuentas.</summary>
public interface IProteccionDeRh
{
    /// <summary>Falla si nadie más de RH puede entrar. Se llama en la transacción que le quita el acceso.</summary>
    Task ExigirOtraPersonaDeRh(Guid idEmpleado, CancellationToken cancelacion);
}

public sealed class AdministrarUsuarios(
    IUsuarios usuarios, IProteccionDeRh proteccionDeRh, ITransacciones transacciones)
{
    public async Task<Listado<UsuarioDto>> Listar(
        FiltroUsuarios filtro, Pagina pagina, CancellationToken cancelacion)
    {
        var (registros, total) = await usuarios.Listar(filtro, pagina, cancelacion);
        return new Listado<UsuarioDto>([.. registros.Select(UsuarioDto.De)], total);
    }

    public async Task<UsuarioDto> Ver(Guid id, CancellationToken cancelacion) =>
        UsuarioDto.De(await Existente(id, cancelacion));

    public async Task<UsuarioDto> CambiarEmail(Guid id, string email, CancellationToken cancelacion)
    {
        var editado = await Existente(id, cancelacion) with { Email = email.ToLowerInvariant() };
        if (!await usuarios.CambiarEmail(id, editado.Email, cancelacion))
        {
            throw new UsuarioNoEncontradoException(id);
        }

        return UsuarioDto.De(editado);
    }

    public Task Borrar(Guid id, CancellationToken cancelacion) =>
        transacciones.Ejecutar(
            async () =>
            {
                if ((await Existente(id, cancelacion)).IdEmpleado is { } idEmpleado)
                {
                    await proteccionDeRh.ExigirOtraPersonaDeRh(idEmpleado, cancelacion);
                }

                if (!await usuarios.Borrar(id, cancelacion))
                {
                    throw new UsuarioNoEncontradoException(id);
                }
            },
            cancelacion);

    private async Task<Usuario> Existente(Guid id, CancellationToken cancelacion) =>
        await usuarios.Buscar(id, cancelacion) ?? throw new UsuarioNoEncontradoException(id);
}
