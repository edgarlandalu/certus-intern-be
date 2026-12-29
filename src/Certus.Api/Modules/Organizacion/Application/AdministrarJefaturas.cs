using Certus.Api.Modules.Organizacion.Domain;
using Certus.Api.Shared;

namespace Certus.Api.Modules.Organizacion.Application;

/// <param name="Estatus">A: vigente, B: baja.</param>
public sealed record JefaturaDto(
    Guid Id,
    Guid IdDepartamento,
    Guid IdPuesto,
    Guid? IdDepartamentoResponde,
    Guid? IdEmpleado,
    DateTime FechaAlta,
    string Estatus)
{
    public static JefaturaDto De(Jefatura jefatura) => new(
        jefatura.Id,
        jefatura.IdDepartamento,
        jefatura.IdPuesto,
        jefatura.IdDepartamentoResponde,
        jefatura.IdEmpleado,
        jefatura.FechaAlta.UtcDateTime,
        jefatura.Estatus);
}

/// <param name="IdDepartamentoResponde">Departamento del que depende; vacío en la cima de la jerarquía.</param>
/// <param name="IdEmpleado">Jefe; si está vacío, cuenta quien ocupe el puesto.</param>
public sealed record DatosJefatura(
    Guid IdDepartamento, Guid IdPuesto, Guid? IdDepartamentoResponde = null, Guid? IdEmpleado = null);

/// <summary>Lo que organizacion necesita de empleados.</summary>
public interface IDirectorioEmpleados
{
    Task<bool> Existe(Guid idEmpleado, CancellationToken cancelacion);
}

public sealed class AdministrarJefaturas(
    IJefaturas jefaturas,
    IRepositorio<Departamento> departamentos,
    IRepositorio<Puesto> puestos,
    IDirectorioEmpleados empleados,
    TimeProvider reloj)
{
    /// <summary>Incluye las dadas de baja.</summary>
    public async Task<IEnumerable<JefaturaDto>> Listar(CancellationToken cancelacion) =>
        (await jefaturas.Listar(cancelacion)).Select(JefaturaDto.De);

    public async Task<JefaturaDto> Crear(DatosJefatura datos, CancellationToken cancelacion)
    {
        await ValidarReferencias(datos, cancelacion);
        var jefatura = new Jefatura(
            Guid.NewGuid(),
            datos.IdDepartamento,
            datos.IdPuesto,
            datos.IdDepartamentoResponde,
            datos.IdEmpleado,
            reloj.GetUtcNow());
        await jefaturas.Crear(jefatura, cancelacion);
        return JefaturaDto.De(jefatura);
    }

    public async Task DarDeBaja(Guid id, CancellationToken cancelacion)
    {
        if (!await jefaturas.DarDeBaja(id, cancelacion))
        {
            throw new JefaturaNoEncontradaException(id);
        }
    }

    private async Task ValidarReferencias(DatosJefatura datos, CancellationToken cancelacion)
    {
        await ExigirDepartamento(datos.IdDepartamento, cancelacion);
        if (datos.IdDepartamentoResponde is { } superior)
        {
            await ExigirDepartamento(superior, cancelacion);
        }

        if (await puestos.Buscar(datos.IdPuesto, cancelacion) is null)
        {
            throw new PuestoNoEncontradoException(datos.IdPuesto);
        }

        if (datos.IdEmpleado is { } idEmpleado && !await empleados.Existe(idEmpleado, cancelacion))
        {
            throw new EmpleadoJefeNoEncontradoException(idEmpleado);
        }
    }

    private async Task ExigirDepartamento(Guid id, CancellationToken cancelacion)
    {
        if (await departamentos.Buscar(id, cancelacion) is null)
        {
            throw new DepartamentoNoEncontradoException(id);
        }
    }
}
