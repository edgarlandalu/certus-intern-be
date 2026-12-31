namespace Certus.Api.Modules.Vacaciones.Domain;

public sealed class VacacionesInvalidasException(string mensaje) : Exception(mensaje);

/// <summary>RH debe completar un dato antes de que la persona pueda solicitar.</summary>
public sealed class DatosIncompletosException(string mensaje) : Exception(mensaje);

public sealed class AccionNoPermitidaException(string mensaje) : Exception(mensaje);

public sealed class LimitePermisoException(string mensaje) : Exception(mensaje);

public sealed class SaldoInsuficienteException(int solicitados, int disponibles) : Exception(
    $"Saldo insuficiente: se solicitan {solicitados} días y hay {disponibles} disponibles");

public sealed class SolicitudEncimadaException() : Exception(
    "Ya existe una solicitud pendiente o aprobada en esas fechas");

public sealed class SolicitudNoEncontradaException(Guid id) : Exception(
    $"Solicitud de vacaciones con id {id} no encontrada");

public sealed class SolicitudNoDisponibleException() : Exception(
    "La solicitud ya cambió de estado; consúltala de nuevo");

public sealed class MotivoNoEncontradoException(Guid id) : Exception($"Motivo de permiso con id {id} no encontrado");

public sealed class MotivoRepetidoException(string nombre) : Exception(
    $"Ya existe un motivo de permiso llamado {nombre}");

public sealed class SolicitanteNoEncontradoException(Guid id) : Exception($"Empleado con id {id} no encontrado");
