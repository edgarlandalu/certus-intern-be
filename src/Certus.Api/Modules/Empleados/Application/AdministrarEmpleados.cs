using Certus.Api.Modules.Empleados.Domain;
using Certus.Api.Shared;

namespace Certus.Api.Modules.Empleados.Application;

/// <summary>Lo que necesita de roles quien edita o borra empleados.</summary>
public interface IProteccionDeRh
{
    /// <summary>Falla si nadie más de RH puede entrar. Se llama en la transacción que le quita el acceso.</summary>
    Task ExigirOtraPersonaDeRh(Guid idEmpleado, CancellationToken cancelacion);
}

public sealed class AdministrarEmpleados(
    IEmpleados empleados, IProteccionDeRh proteccionDeRh, ITransacciones transacciones, TimeProvider reloj)
{
    public async Task<EmpleadoDto> Crear(
        CambiosEmpleado datos, AlcanceEmpleados alcance, CancellationToken cancelacion)
    {
        var empleado = datos.AplicarA(new Empleado { Id = Guid.NewGuid(), Fecha = reloj.GetUtcNow() });
        ExigirQueModifique(alcance, empleado);
        if (empleado.IdPuesto is not null && !alcance.AsignaPuestos)
        {
            throw new CambioReservadoException("Solo RH puede asignar el puesto");
        }

        await empleados.Crear(empleado, cancelacion);
        return EmpleadoDto.De(empleado, alcance);
    }

    public async Task<EmpleadoDto> Editar(
        Guid id, CambiosEmpleado cambios, AlcanceEmpleados alcance, CancellationToken cancelacion)
    {
        var actual = await empleados.BuscarVisible(id, alcance, cancelacion);
        var editado = cambios.AplicarA(actual) with { Actualizacion = reloj.GetUtcNow() };

        // En ambos departamentos: tampoco puede sacarlo de su área.
        ExigirQueModifique(alcance, actual);
        ExigirQueModifique(alcance, editado);
        ExigirCambiosPermitidos(alcance, actual, editado);

        await transacciones.Ejecutar(
            async () =>
            {
                if (editado.Estatus != Empleado.Activo)
                {
                    await proteccionDeRh.ExigirOtraPersonaDeRh(id, cancelacion);
                }

                if (!await empleados.Actualizar(editado, cancelacion))
                {
                    throw new EmpleadoNoEncontradoException(id);
                }
            },
            cancelacion);
        return EmpleadoDto.De(editado, alcance);
    }

    public async Task Borrar(Guid id, AlcanceEmpleados alcance, CancellationToken cancelacion)
    {
        ExigirQueModifique(alcance, await empleados.BuscarVisible(id, alcance, cancelacion));
        await transacciones.Ejecutar(
            async () =>
            {
                if (await empleados.TieneHistorial(id, cancelacion))
                {
                    throw new EmpleadoConHistorialException(id);
                }

                await proteccionDeRh.ExigirOtraPersonaDeRh(id, cancelacion);
                if (!await empleados.Borrar(id, cancelacion))
                {
                    throw new EmpleadoNoEncontradoException(id);
                }
            },
            cancelacion);
    }

    private static void ExigirQueModifique(AlcanceEmpleados alcance, Empleado empleado)
    {
        if (!alcance.Modifica(empleado.Id, empleado.IdDepartamento))
        {
            throw new EmpleadoFueraDeAlcanceException();
        }
    }

    private static void ExigirCambiosPermitidos(AlcanceEmpleados alcance, Empleado actual, Empleado editado)
    {
        var cambiaPuesto = editado.IdPuesto != actual.IdPuesto;
        var cambiaDatosLaborales = cambiaPuesto
            || editado.Alta != actual.Alta
            || editado.Estatus != actual.Estatus
            || editado.IdDepartamento != actual.IdDepartamento;
        if (cambiaDatosLaborales && !alcance.ModificaDatosLaborales(actual.Id))
        {
            throw new CambioReservadoException(
                "Tu fecha de alta, estatus, puesto y departamento los debe cambiar otra persona de RH");
        }

        if (cambiaPuesto && !alcance.AsignaPuestos)
        {
            throw new CambioReservadoException("Solo RH puede cambiar el puesto");
        }
    }
}
