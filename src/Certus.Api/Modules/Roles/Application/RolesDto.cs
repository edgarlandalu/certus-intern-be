using Certus.Api.Modules.Roles.Domain;

namespace Certus.Api.Modules.Roles.Application;

/// <param name="Rol">El rol base; `Nombre` es el texto visible.</param>
public sealed record RolDto(Guid Id, string Nombre, NombreRol Rol, bool EsOriginal);

/// <inheritdoc cref="RolDto"/>
public sealed record PermisosRolDto(
    Guid IdRol, string Nombre, NombreRol Rol, bool EsOriginal, IReadOnlyList<string> Permisos)
{
    public static PermisosRolDto De(Rol rol) =>
        new(rol.Id, rol.Nombre, rol.Base, rol.EsOriginal, [.. rol.Permisos.Order(StringComparer.Ordinal)]);
}

/// <inheritdoc cref="RolDto"/>
public sealed record RolEmpleadoDto(Guid IdEmpleado, Guid IdRol, string Nombre, NombreRol Rol)
{
    public static RolEmpleadoDto De(Guid idEmpleado, Rol rol) => new(idEmpleado, rol.Id, rol.Nombre, rol.Base);
}

/// <summary>Sin rol asignado, sus datos llegan en null y sin permisos.</summary>
public sealed record MiRolDto(
    Guid IdEmpleado, Guid? IdRol, string? Nombre, NombreRol? Rol, IReadOnlyList<string> Permisos);
