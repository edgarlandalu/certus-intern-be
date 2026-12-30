using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Metadata.Conventions;

namespace Certus.Api.Shared;

public sealed class CertusDbContext(DbContextOptions<CertusDbContext> opciones) : DbContext(opciones)
{
    /// <summary>Cada módulo configura sus tablas en su carpeta Infrastructure.</summary>
    protected override void OnModelCreating(ModelBuilder modelo) =>
        modelo.ApplyConfigurationsFromAssembly(typeof(CertusDbContext).Assembly);

    // Cada índice se declara: el esquema original no tiene uno por cada llave foránea.
    protected override void ConfigureConventions(ModelConfigurationBuilder convenciones) =>
        convenciones.Conventions.Remove(typeof(ForeignKeyIndexConvention));
}

/// <summary>Permite generar migraciones con <c>dotnet ef</c> sin configurar la API ni conectarse a una base.</summary>
public sealed class FabricaParaMigraciones : IDesignTimeDbContextFactory<CertusDbContext>
{
    public CertusDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<CertusDbContext>().UseSqlServer().Options);
}

public static class Referencias
{
    /// <summary>Llave foránea. Sin otra indicación, impide borrar un registro en uso.</summary>
    public static void Referencia(
        this EntityTypeBuilder tabla, Type destino, string columna, DeleteBehavior alBorrar = DeleteBehavior.NoAction) =>
        tabla.HasOne(destino, navigationName: null).WithMany().HasForeignKey(columna).OnDelete(alBorrar);
}
