namespace Certus.Api.Modules.Auditoria.Domain;

/// <summary>Las mismas claves que guarda Python; cada módulo agrega las suyas al migrarse.</summary>
public static class Accion
{
    public const string CuentaEditar = "cuenta.editar";
    public const string CuentaBorrar = "cuenta.borrar";
    public const string EmpleadoCrear = "empleado.crear";
    public const string EmpleadoEditar = "empleado.editar";
    public const string EmpleadoBorrar = "empleado.borrar";
    public const string EmpleadoConsultar = "empleado.consultar";
    public const string EmpleadoListar = "empleado.listar";
    public const string JefaturaCrear = "jefatura.crear";
    public const string JefaturaBaja = "jefatura.baja";
    public const string RolAsignar = "rol.asignar";
    public const string RolQuitar = "rol.quitar";
}

/// <param name="Registro">Id de lo que se tocó.</param>
/// <param name="Campos">Nombres de los campos enviados, nunca sus valores.</param>
public sealed record RegistroAuditoria(
    Guid Id, DateTimeOffset Fecha, string Accion, Guid? IdAutor, string? Registro, string[] Campos, string? Ip);
