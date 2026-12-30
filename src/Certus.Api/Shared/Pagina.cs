namespace Certus.Api.Shared;

/// <summary>Parte de un listado; por defecto, todo.</summary>
public readonly record struct Pagina(int? Limite = null, int Desde = 0);

/// <param name="Total">Cuántos hay en todas las páginas, ya con los filtros.</param>
public sealed record Listado<T>(IReadOnlyList<T> Registros, int Total);
