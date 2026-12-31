using Certus.Api.Modules.Horarios.Domain;
using Certus.Api.Shared;

namespace Certus.Api.Modules.Horarios.Application;

/// <summary>Lo que horarios necesita de empleados y roles.</summary>
public interface IPersonal
{
    Task<UsuarioActual> Usuario(Guid idUsuario, CancellationToken cancelacion);

    /// <summary>Las que no existen no vienen en el resultado.</summary>
    Task<IReadOnlyDictionary<Guid, Persona>> Buscar(IReadOnlyCollection<Guid> idsEmpleado, CancellationToken cancelacion);

    /// <summary>Las activas que ve ese usuario, por apellido.</summary>
    /// <param name="idDepartamento">Null no filtra.</param>
    Task<Listado<Persona>> ListarActivas(
        UsuarioActual usuario, Guid? idDepartamento, Pagina pagina, CancellationToken cancelacion);
}

/// <summary>Lo que horarios necesita del calendario.</summary>
public interface IDescansosOficiales
{
    Task<IReadOnlySet<DateOnly>> Entre(DateOnly desde, DateOnly hasta, CancellationToken cancelacion);
}

public enum TipoAusencia
{
    VACACIONES,
    PERMISO,
}

public sealed record Ausencia(Guid IdEmpleado, DateOnly Desde, DateOnly Hasta, TipoAusencia Tipo);

/// <summary>Lo que horarios necesita de vacaciones.</summary>
public interface IAusencias
{
    /// <summary>Las aprobadas que tocan alguna de esas fechas.</summary>
    Task<IReadOnlyList<Ausencia>> Aprobadas(
        IReadOnlyCollection<Guid> idsEmpleado, DateOnly desde, DateOnly hasta, CancellationToken cancelacion);
}
