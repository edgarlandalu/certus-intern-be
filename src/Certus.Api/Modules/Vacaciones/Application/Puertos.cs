using Certus.Api.Modules.Vacaciones.Domain;

namespace Certus.Api.Modules.Vacaciones.Application;

public sealed record EmpleadoDeVacaciones(Guid Id, string Nombre, DateOnly? Alta, Guid? IdDepartamento);

/// <summary>Lo que vacaciones necesita de empleados, organizacion y roles.</summary>
public interface IPlantilla
{
    Task<EmpleadoDeVacaciones?> Buscar(Guid idEmpleado, CancellationToken cancelacion);

    Task<IReadOnlyDictionary<Guid, EmpleadoDeVacaciones>> Buscar(
        IReadOnlyCollection<Guid> idsEmpleado, CancellationToken cancelacion);

    /// <summary>
    /// Personas activas a cargo de cada departamento, con el gerente de aquel al que responde. Todos los pedidos vienen
    /// en el resultado.
    /// </summary>
    Task<IReadOnlyDictionary<Guid, IReadOnlyList<Encargado>>> Encargados(
        IReadOnlyCollection<Guid> departamentos, CancellationToken cancelacion);

    Task<bool> HayGerenciaGeneral(CancellationToken cancelacion);
}

/// <summary>Lo que vacaciones necesita del calendario.</summary>
public interface IDescansos
{
    /// <summary>Los oficiales de la ley y los que registró RH.</summary>
    Task<IReadOnlySet<DateOnly>> Entre(DateOnly desde, DateOnly hasta, CancellationToken cancelacion);
}

/// <summary>Lo que vacaciones necesita de horarios.</summary>
public interface IHorariosDePersonas
{
    /// <summary>Si la persona trabaja o descansa cada día. Las fechas sin horario no vienen en el resultado.</summary>
    Task<IReadOnlyDictionary<DateOnly, bool>> Trabaja(
        Guid idEmpleado, DateOnly desde, DateOnly hasta, CancellationToken cancelacion);
}

/// <summary>Lo que vacaciones necesita de roles.</summary>
public interface IUsuarios
{
    Task<UsuarioActual> Buscar(Guid idUsuario, CancellationToken cancelacion);
}

public static class PlantillaDeUno
{
    public static async Task<IReadOnlyList<Encargado>> EncargadosDe(
        this IPlantilla plantilla, Guid? idDepartamento, CancellationToken cancelacion) =>
        idDepartamento is { } id ? (await plantilla.Encargados([id], cancelacion))[id] : [];
}
