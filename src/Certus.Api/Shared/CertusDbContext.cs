using Microsoft.EntityFrameworkCore;

namespace Certus.Api.Shared;

public sealed class CertusDbContext(DbContextOptions<CertusDbContext> opciones) : DbContext(opciones);
