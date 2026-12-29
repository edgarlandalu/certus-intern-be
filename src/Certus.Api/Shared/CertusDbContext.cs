using Microsoft.EntityFrameworkCore;

namespace Certus.Api.Shared;

public sealed class CertusDbContext(DbContextOptions<CertusDbContext> opciones) : DbContext(opciones)
{
    /// <summary>Cada módulo configura sus tablas en su carpeta Infrastructure.</summary>
    protected override void OnModelCreating(ModelBuilder modelo) =>
        modelo.ApplyConfigurationsFromAssembly(typeof(CertusDbContext).Assembly);
}
