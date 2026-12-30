using Certus.Api.Modules.Usuarios.Domain;
using Certus.Api.Shared;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Certus.Api.Modules.Usuarios.Infrastructure;

public sealed class RepositorioUsuarios(CertusDbContext db) : IUsuarios
{
    // Sin el hash de la contraseña: este módulo no lo necesita.
    private IQueryable<Usuario> Cuentas => db.Set<UsuarioModel>()
        .Select(u => new Usuario { Id = u.Id, Email = u.Email, IdEmpleado = u.IdEmpleado });

    public Task<Listado<Usuario>> Listar(FiltroUsuarios filtro, Pagina pagina, CancellationToken cancelacion)
    {
        var consulta = Cuentas;
        if (filtro.Buscar is not null)
        {
            consulta = consulta.ConPalabras(filtro.Buscar, u => u.Email);
        }

        if (filtro.IdEmpleado is not null)
        {
            consulta = consulta.Where(u => u.IdEmpleado == filtro.IdEmpleado);
        }

        return consulta.OrderBy(u => u.Email).Paginar(pagina, cancelacion);
    }

    public Task<Usuario?> Buscar(Guid id, CancellationToken cancelacion) =>
        Cuentas.SingleOrDefaultAsync(u => u.Id == id, cancelacion);

    public async Task<bool> CambiarEmail(Guid id, string email, CancellationToken cancelacion)
    {
        try
        {
            return await db.Set<UsuarioModel>().Where(u => u.Id == id)
                .ExecuteUpdateAsync(cambios => cambios.SetProperty(u => u.Email, email), cancelacion) > 0;
        }
        catch (SqlException error) when (error.EsDuplicado())
        {
            throw new CorreoRegistradoException();
        }
    }

    // Sus sesiones se borran en cascada.
    public async Task<bool> Borrar(Guid id, CancellationToken cancelacion) =>
        await db.Set<UsuarioModel>().Where(u => u.Id == id).ExecuteDeleteAsync(cancelacion) > 0;
}
