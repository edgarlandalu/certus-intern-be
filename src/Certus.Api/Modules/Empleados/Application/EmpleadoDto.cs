using Certus.Api.Modules.Empleados.Domain;

namespace Certus.Api.Modules.Empleados.Application;

/// <summary>El expediente, con null en lo que el usuario no puede ver.</summary>
public sealed record EmpleadoDto(
    Guid Id,
    string? Codigo,
    string? Credencial,
    string? Paterno,
    string? Materno,
    string? Nombre,
    string? Estatus,
    string? Genero,
    DateOnly? FechaNacimiento,
    DateTime? Alta,
    DateTime? AltaImss,
    DateTime? Baja,
    DateTime? BajaImss,
    string? Email,
    string? CorreoEmpresarial,
    string? CorreoPersonal,
    string? Imagen,
    Guid? IdDepartamento,
    Guid? IdPuesto,
    Guid? IdOficina,
    short? Contrato,
    Guid? IdPerfil,
    DateTime? Fecha,
    DateTime? Actualizacion,
    string? JsonEnvioAltaSap,
    string? JsonRespuestaAltaSap,
    string? EnvioBajaSap,
    DateTime? FechaEnvioBajaSap,
    string? RespuestaBajaSap)
{
    public static EmpleadoDto De(Empleado empleado, AlcanceEmpleados alcance)
    {
        var personales = alcance.VeDatosPersonales(empleado.Id) ? empleado : null;
        var sap = alcance.VeDatosDeSap ? empleado : null;
        return new EmpleadoDto(
            empleado.Id,
            empleado.Codigo,
            empleado.Credencial,
            empleado.Paterno,
            empleado.Materno,
            empleado.Nombre,
            empleado.Estatus,
            personales?.Genero,
            personales?.FechaNacimiento,
            empleado.Alta?.UtcDateTime,
            personales?.AltaImss?.UtcDateTime,
            empleado.Baja?.UtcDateTime,
            personales?.BajaImss?.UtcDateTime,
            empleado.Email,
            empleado.CorreoEmpresarial,
            personales?.CorreoPersonal,
            empleado.Imagen,
            empleado.IdDepartamento,
            empleado.IdPuesto,
            empleado.IdOficina,
            empleado.Contrato,
            empleado.IdPerfil,
            empleado.Fecha?.UtcDateTime,
            empleado.Actualizacion?.UtcDateTime,
            sap?.JsonEnvioAltaSap,
            sap?.JsonRespuestaAltaSap,
            sap?.EnvioBajaSap,
            sap?.FechaEnvioBajaSap?.UtcDateTime,
            sap?.RespuestaBajaSap);
    }
}
