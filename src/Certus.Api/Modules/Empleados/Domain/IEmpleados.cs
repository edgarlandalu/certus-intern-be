using Certus.Api.Shared;

namespace Certus.Api.Modules.Empleados.Domain;

/// <summary>Null no filtra.</summary>
/// <param name="Buscar">Palabras del nombre completo o del código.</param>
public sealed record FiltroEmpleados(string? Buscar = null, string? Estatus = null, Guid? IdDepartamento = null);

public interface IEmpleados
{
    Task<Listado<Empleado>> Listar(
        AlcanceEmpleados alcance, FiltroEmpleados filtro, Pagina pagina, CancellationToken cancelacion);

    Task<Empleado?> Buscar(Guid id, CancellationToken cancelacion);

    Task Crear(Empleado empleado, CancellationToken cancelacion);

    /// <returns>false si el empleado ya no existe.</returns>
    Task<bool> Actualizar(Empleado empleado, CancellationToken cancelacion);

    /// <summary>Borra también su cuenta. Se llama dentro de una transacción.</summary>
    /// <returns>false si el empleado no existe.</returns>
    Task<bool> Borrar(Guid id, CancellationToken cancelacion);

    /// <summary>Vacaciones, jefaturas o cambios de roles.</summary>
    Task<bool> TieneHistorial(Guid id, CancellationToken cancelacion);
}
