using Certus.Api.Modules.Calendario.Application;
using Certus.Api.Modules.Empleados.Infrastructure;
using Certus.Api.Shared;
using Microsoft.EntityFrameworkCore;

namespace Certus.Api.Modules.Calendario.Infrastructure;

public sealed class Colaboradores(CertusDbContext db) : IColaboradores
{
    public async Task<IReadOnlyList<Colaborador>> ActivosConNacimiento(CancellationToken cancelacion)
    {
        var empleados = await db.Set<EmpleadoModel>()
            .Where(e => e.Estatus == EmpleadoModel.Activo && e.FechaNacimiento != null)
            .Select(e => new { e.Nombre, e.Paterno, e.Materno, Nacimiento = e.FechaNacimiento!.Value })
            .ToListAsync(cancelacion);

        return empleados
            .Select(e => new Colaborador(NombreCompleto(e.Nombre, e.Paterno, e.Materno), e.Nacimiento))
            .Where(c => c.Nombre.Length > 0)
            .ToList();
    }

    private static string NombreCompleto(params string?[] partes) =>
        string.Join(' ', partes.Where(parte => !string.IsNullOrEmpty(parte)));
}
