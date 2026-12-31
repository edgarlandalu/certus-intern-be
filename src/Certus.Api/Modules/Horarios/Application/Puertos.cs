using Certus.Api.Modules.Horarios.Domain;

namespace Certus.Api.Modules.Horarios.Application;

/// <summary>Lo que horarios necesita de empleados y roles.</summary>
public interface IPersonal
{
    Task<UsuarioActual> Usuario(Guid idUsuario, CancellationToken cancelacion);

    /// <summary>Las que no existen no vienen en el resultado.</summary>
    Task<IReadOnlyDictionary<Guid, Persona>> Buscar(IReadOnlyCollection<Guid> idsEmpleado, CancellationToken cancelacion);
}

/// <summary>Lo que horarios necesita del calendario.</summary>
public interface IDescansosOficiales
{
    Task<IReadOnlySet<DateOnly>> Entre(DateOnly desde, DateOnly hasta, CancellationToken cancelacion);
}
