using Certus.Api.Modules.Auditoria.Domain;

namespace Certus.Api.Modules.Auditoria.Application;

public interface IRegistrosAuditoria
{
    Task Crear(RegistroAuditoria registro, CancellationToken cancelacion);
}

/// <summary>Deja rastro de una acción sensible. Nunca recibe contraseñas ni tokens.</summary>
// shortcut: se guarda después de la acción y no en su transacción, como en Python; si el proceso cae entre ambas, el
// rastro se pierde. Compartir la transacción si la auditoría debe ser completa por ley.
public sealed class RegistrarAccion(IRegistrosAuditoria registros, TimeProvider reloj)
{
    public Task Ejecutar(
        string accion, Guid? registro, string[] campos, Guid idAutor, string? ip, CancellationToken cancelacion) =>
        registros.Crear(
            new RegistroAuditoria(
                Guid.NewGuid(),
                reloj.GetUtcNow(),
                accion,
                idAutor,
                registro?.ToString(),
                [.. campos.Order(StringComparer.Ordinal)],
                ip),
            cancelacion);
}
