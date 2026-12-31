using Certus.Api.Shared;
using Microsoft.EntityFrameworkCore;

namespace Certus.Api.Comandos;

/// <summary>Crea o actualiza el esquema. Es un paso aparte: la API nunca migra al arrancar.</summary>
public sealed class Migrar(CertusDbContext db)
{
    public async Task<string> Ejecutar(CancellationToken cancelacion)
    {
        if (await db.Database.CanConnectAsync(cancelacion)
            && !(await db.Database.GetAppliedMigrationsAsync(cancelacion)).Any()
            && await EsDeAlembic(cancelacion))
        {
            throw new ComandoFallidoException(
                "El esquema de esta base lo creó Alembic: ejecuta antes scripts/adoptar-esquema.sql, una sola vez");
        }

        await db.Database.MigrateAsync(cancelacion);
        return "El esquema está al día";
    }

    private async Task<bool> EsDeAlembic(CancellationToken cancelacion) =>
        await db.Database
            .SqlQuery<int>($"SELECT COUNT(*) AS Value FROM sys.tables WHERE name = 'alembic_version'")
            .SingleAsync(cancelacion) > 0;
}
