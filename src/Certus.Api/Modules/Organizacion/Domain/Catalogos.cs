using Certus.Api.Shared;

namespace Certus.Api.Modules.Organizacion.Domain;

public sealed record Departamento(Guid Id, string Nombre, string? Descripcion) : IRegistro;

public sealed record Puesto(Guid Id, string Nombre, int Nivel, string? Descripcion) : IRegistro;

/// <param name="Fecha">La asigna el sistema al crearla.</param>
public sealed record Oficina(Guid Id, string Nombre, DateTimeOffset? Fecha) : IRegistro;
