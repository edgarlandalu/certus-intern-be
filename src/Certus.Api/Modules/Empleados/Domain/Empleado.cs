using Certus.Api.Shared;

namespace Certus.Api.Modules.Empleados.Domain;

/// <summary>Expediente. Todos los campos son opcionales, como en la tabla de origen.</summary>
public sealed record Empleado : IRegistro
{
    public const string Activo = "A";

    public required Guid Id { get; init; }
    public string? Codigo { get; init; }
    public string? Credencial { get; init; }
    public string? Paterno { get; init; }
    public string? Materno { get; init; }
    public string? Nombre { get; init; }
    public string? Estatus { get; init; }
    public string? Genero { get; init; }
    public DateOnly? FechaNacimiento { get; init; }
    public DateTimeOffset? Alta { get; init; }
    public DateTimeOffset? AltaImss { get; init; }
    public DateTimeOffset? Baja { get; init; }
    public DateTimeOffset? BajaImss { get; init; }
    public string? Email { get; init; }
    public string? CorreoEmpresarial { get; init; }
    public string? CorreoPersonal { get; init; }

    /// <summary>Ruta o URL de la foto, no el archivo.</summary>
    public string? Imagen { get; init; }

    public Guid? IdDepartamento { get; init; }
    public Guid? IdPuesto { get; init; }
    public Guid? IdOficina { get; init; }
    public short? Contrato { get; init; }
    public Guid? IdPerfil { get; init; }

    /// <summary>La asigna el sistema al crearlo.</summary>
    public DateTimeOffset? Fecha { get; init; }

    /// <summary>La asigna el sistema en cada edición.</summary>
    public DateTimeOffset? Actualizacion { get; init; }

    // Los escribe la integración con SAP; la API solo los muestra a RH.
    public string? JsonEnvioAltaSap { get; init; }
    public string? JsonRespuestaAltaSap { get; init; }
    public string? EnvioBajaSap { get; init; }
    public DateTimeOffset? FechaEnvioBajaSap { get; init; }
    public string? RespuestaBajaSap { get; init; }

    public static string NombreCompleto(string? nombre, string? paterno, string? materno) =>
        string.Join(' ', new[] { nombre, paterno, materno }.Where(parte => !string.IsNullOrEmpty(parte)));
}
