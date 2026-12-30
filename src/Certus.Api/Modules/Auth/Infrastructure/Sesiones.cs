using Certus.Api.Modules.Auth.Application;
using Certus.Api.Shared;
using Microsoft.EntityFrameworkCore;

namespace Certus.Api.Modules.Auth.Infrastructure;

public sealed class Sesiones(CertusDbContext db) : ISesiones, IAperturaDeSesiones, ICierreDeSesiones
{
    private DbSet<SesionModel> Tabla => db.Set<SesionModel>();

    public Task<SesionGuardada?> Buscar(string hashToken, CancellationToken cancelacion) =>
        Tabla.Where(sesion => sesion.TokenHash == hashToken)
            .Select(sesion => new SesionGuardada(
                sesion.IdUsuario,
                sesion.Vencimiento,
                db.UsuariosConAcceso().Any(usuario => usuario.Id == sesion.IdUsuario)))
            .SingleOrDefaultAsync(cancelacion);

    public Task Crear(
        string hashToken, Guid idUsuario, DateTimeOffset creacion, DateTimeOffset vencimiento, CancellationToken cancelacion)
    {
        Tabla.Add(new SesionModel
        {
            TokenHash = hashToken,
            IdUsuario = idUsuario,
            Creacion = creacion,
            Vencimiento = vencimiento,
        });
        return db.SaveChangesAsync(cancelacion);
    }

    public Task Borrar(string hashToken, CancellationToken cancelacion) =>
        Tabla.Where(sesion => sesion.TokenHash == hashToken).ExecuteDeleteAsync(cancelacion);

    public Task BorrarDeUsuario(Guid idUsuario, string? excepto, CancellationToken cancelacion)
    {
        var suyas = Tabla.Where(sesion => sesion.IdUsuario == idUsuario);
        return (excepto is null ? suyas : suyas.Where(sesion => sesion.TokenHash != excepto))
            .ExecuteDeleteAsync(cancelacion);
    }

    public Task BorrarVencidas(DateTimeOffset ahora, CancellationToken cancelacion) =>
        Tabla.Where(sesion => sesion.Vencimiento <= ahora).ExecuteDeleteAsync(cancelacion);
}
