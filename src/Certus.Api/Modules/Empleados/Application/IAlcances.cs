using Certus.Api.Modules.Empleados.Domain;

namespace Certus.Api.Modules.Empleados.Application;

/// <summary>Lo que necesita de roles quien consulta o cambia expedientes.</summary>
public interface IAlcances
{
    Task<AlcanceEmpleados> DeUsuario(Guid idUsuario, CancellationToken cancelacion);
}
