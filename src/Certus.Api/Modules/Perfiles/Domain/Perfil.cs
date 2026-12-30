using Certus.Api.Shared;

namespace Certus.Api.Modules.Perfiles.Domain;

/// <summary>Agrupa departamento, puesto y oficina bajo un nombre. No concede permisos.</summary>
/// <param name="Fecha">La asigna el sistema al crearlo.</param>
/// <param name="Actualizacion">La asigna el sistema en cada edición.</param>
public sealed record Perfil(
    Guid Id,
    string Nombre,
    Guid? IdDepartamento,
    Guid? IdPuesto,
    Guid? IdOficina,
    string? Estatus,
    DateTimeOffset? Fecha,
    DateTimeOffset? Actualizacion) : IRegistro;
