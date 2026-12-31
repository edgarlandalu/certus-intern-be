namespace Certus.Api.Modules.Auditoria.Domain;

/// <summary>No cambies una clave existente: ya está guardada en registros anteriores.</summary>
public static class Accion
{
    public const string AccesoEntrar = "acceso.entrar";
    public const string AccesoFallido = "acceso.fallido";
    public const string CuentaCrear = "cuenta.crear";
    public const string CuentaEditar = "cuenta.editar";
    public const string CuentaBorrar = "cuenta.borrar";
    public const string PasswordCambiar = "password.cambiar";
    public const string PasswordRestablecer = "password.restablecer";
    public const string EmpleadoCrear = "empleado.crear";
    public const string EmpleadoEditar = "empleado.editar";
    public const string EmpleadoBorrar = "empleado.borrar";
    public const string EmpleadoConsultar = "empleado.consultar";
    public const string EmpleadoListar = "empleado.listar";
    public const string JefaturaCrear = "jefatura.crear";
    public const string JefaturaBaja = "jefatura.baja";
    public const string RolAsignar = "rol.asignar";
    public const string RolQuitar = "rol.quitar";
    public const string SaldoAjustar = "saldo.ajustar";
    public const string HorarioEditar = "horario.editar";
    public const string HorarioAsignar = "horario.asignar";
    public const string HorarioCambiarDia = "horario.cambiar_dia";
}

/// <param name="Registro">Id de lo que se tocó, o el correo de un acceso fallido.</param>
/// <param name="Campos">Nombres de los campos enviados, nunca sus valores.</param>
public sealed record RegistroAuditoria(
    Guid Id, DateTimeOffset Fecha, string Accion, Guid? IdAutor, string? Registro, string[] Campos, string? Ip);
