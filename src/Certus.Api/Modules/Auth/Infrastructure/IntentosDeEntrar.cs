using Certus.Api.Modules.Auth.Application;
using Certus.Api.Shared;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Certus.Api.Modules.Auth.Infrastructure;

public sealed class IntentosDeEntrar(CertusDbContext db) : IIntentosDeEntrar
{
    private DbSet<IntentosModel> Tabla => db.Set<IntentosModel>();

    public async Task<bool> Reservar(
        string correo, int maximo, DateTimeOffset ahora, DateTimeOffset vencimiento, CancellationToken cancelacion)
    {
        // Los de todos los correos, para que la tabla no crezca sin fin.
        await Tabla.Where(fila => fila.Vencimiento <= ahora).ExecuteDeleteAsync(cancelacion);

        // Si la fila existe pero no se puede crear, está llena u otra petición acaba de crearla.
        return await Sumar(correo, maximo, vencimiento, cancelacion)
            || await Crear(correo, vencimiento, cancelacion)
            || await Sumar(correo, maximo, vencimiento, cancelacion);
    }

    public Task Olvidar(string correo, CancellationToken cancelacion) =>
        Tabla.Where(fila => fila.Email == correo).ExecuteDeleteAsync(cancelacion);

    private async Task<bool> Sumar(
        string correo, int maximo, DateTimeOffset vencimiento, CancellationToken cancelacion) =>
        await Tabla.Where(fila => fila.Email == correo && fila.Intentos < maximo)
            .ExecuteUpdateAsync(
                cambios => cambios
                    .SetProperty(fila => fila.Intentos, fila => fila.Intentos + 1)
                    .SetProperty(fila => fila.Vencimiento, vencimiento),
                cancelacion) > 0;

    /// <returns>false si la fila ya existe.</returns>
    private async Task<bool> Crear(string correo, DateTimeOffset vencimiento, CancellationToken cancelacion)
    {
        var fila = Tabla.Add(new IntentosModel { Email = correo, Intentos = 1, Vencimiento = vencimiento });
        try
        {
            await db.SaveChangesAsync(cancelacion);
            return true;
        }
        catch (DbUpdateException error) when (error.InnerException is SqlException causa && causa.EsDuplicado())
        {
            return false;
        }
        finally
        {
            // Si no, el siguiente guardado de esta petición volvería a intentarlo.
            fila.State = EntityState.Detached;
        }
    }
}

public sealed class IntentosModel
{
    public required string Email { get; init; }
    public int Intentos { get; init; }
    public DateTimeOffset Vencimiento { get; init; }
}

public sealed class IntentosConfiguration : IEntityTypeConfiguration<IntentosModel>
{
    public void Configure(EntityTypeBuilder<IntentosModel> tabla)
    {
        tabla.ToTable("intentos_login");
        tabla.HasKey(fila => fila.Email);
        tabla.Property(fila => fila.Email).HasColumnName("email").HasMaxLength(254).IsUnicode(false);
        tabla.Property(fila => fila.Intentos).HasColumnName("intentos");
        tabla.Property(fila => fila.Vencimiento).HasColumnName("vencimiento");
        tabla.HasIndex(fila => fila.Vencimiento).HasDatabaseName("ix_intentos_login_vencimiento");
    }
}
