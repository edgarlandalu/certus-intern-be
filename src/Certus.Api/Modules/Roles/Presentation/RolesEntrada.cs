using Certus.Api.Modules.Roles.Domain;
using Certus.Api.Shared;

namespace Certus.Api.Modules.Roles.Presentation;

/// <param name="Rol">Rol base, distinto de RH. No se puede cambiar después.</param>
/// <param name="Permisos">Si falta, los iniciales del rol base.</param>
public sealed record CrearRolRequest(string Nombre, NombreRol Rol, IReadOnlySet<string>? Permisos = null);

public sealed record RenombrarRolRequest(string Nombre);

/// <param name="Permisos">Lista completa: sustituye a la anterior.</param>
public sealed record EditarPermisosRolRequest(IReadOnlySet<string> Permisos);

public sealed record AsignarRolRequest(Guid IdRol);

public static class RolesEntrada
{
    private const int MaximoNombre = 50;

    public static async Task<CrearRolRequest> LeerAlta(HttpRequest peticion, CancellationToken cancelacion)
    {
        var entrada = await Entrada.DelCuerpo(peticion, cancelacion);
        var nombre = Nombre(entrada);
        var rol = entrada.Opcion<NombreRol>("rol", obligatorio: true);
        var permisos = entrada.Conjunto("permisos", Permiso.Todos);
        entrada.Validar();
        return new CrearRolRequest(nombre!, rol!.Value, permisos);
    }

    public static async Task<string> LeerNombre(HttpRequest peticion, CancellationToken cancelacion)
    {
        var entrada = await Entrada.DelCuerpo(peticion, cancelacion);
        var nombre = Nombre(entrada);
        entrada.Validar();
        return nombre!;
    }

    public static async Task<IReadOnlySet<string>> LeerPermisos(HttpRequest peticion, CancellationToken cancelacion)
    {
        var entrada = await Entrada.DelCuerpo(peticion, cancelacion);
        var permisos = entrada.Conjunto("permisos", Permiso.Todos, obligatorio: true);
        entrada.Validar();
        return permisos!;
    }

    public static async Task<Guid> LeerIdRol(HttpRequest peticion, CancellationToken cancelacion)
    {
        var entrada = await Entrada.DelCuerpo(peticion, cancelacion);
        var id = entrada.Id("id_rol", obligatorio: true);
        entrada.Validar();
        return id!.Value;
    }

    private static string? Nombre(Entrada entrada) =>
        entrada.Texto("nombre", MaximoNombre, minimo: 1, obligatorio: true);
}
