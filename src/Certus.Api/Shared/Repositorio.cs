using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Certus.Api.Shared;

/// <summary>
/// Persistencia común de un registro. La base decide si está duplicado o en uso, así que la regla se cumple también
/// con peticiones simultáneas; cada repositorio indica con qué excepción de dominio se informa.
/// </summary>
public abstract class Repositorio<T>(CertusDbContext db) : IRepositorio<T> where T : class, IRegistro
{
    protected DbSet<T> Tabla => db.Set<T>();

    public async Task<IReadOnlyList<T>> Listar(CancellationToken cancelacion) =>
        await Tabla.AsNoTracking().ToListAsync(cancelacion);

    public Task<T?> Buscar(Guid id, CancellationToken cancelacion) =>
        Tabla.SingleOrDefaultAsync(r => r.Id == id, cancelacion);

    public Task Crear(T registro, CancellationToken cancelacion)
    {
        db.Add(registro);
        return Guardar(cancelacion);
    }

    public async Task<bool> Actualizar(T registro, CancellationToken cancelacion)
    {
        if (await Tabla.FindAsync([registro.Id], cancelacion) is not { } guardado)
        {
            return false;
        }

        // Escribe solo las columnas que cambiaron: dos ediciones simultáneas de campos distintos no se pisan.
        db.Entry(guardado).CurrentValues.SetValues(registro);
        try
        {
            await Guardar(cancelacion);
            return true;
        }
        catch (DbUpdateConcurrencyException) // Lo borraron después de leerlo.
        {
            return false;
        }
    }

    public virtual async Task<bool> Borrar(Guid id, CancellationToken cancelacion)
    {
        try
        {
            return await Tabla.Where(r => r.Id == id).ExecuteDeleteAsync(cancelacion) > 0;
        }
        catch (SqlException error) when (error.EsDeReferencia() && EnUso(id) is not null)
        {
            throw EnUso(id)!;
        }
    }

    /// <summary>Error si la tabla rechaza el registro; null deja pasar el de la base.</summary>
    protected virtual Exception? Duplicado() => null;

    /// <summary>Error si el registro apunta a otro que no existe; si no se define, se informa como duplicado.</summary>
    protected virtual Exception? ReferenciaInexistente() => Duplicado();

    /// <summary>Error si otras filas apuntan al registro que se borra; null deja pasar el de la base.</summary>
    protected virtual Exception? EnUso(Guid id) => null;

    private async Task Guardar(CancellationToken cancelacion)
    {
        try
        {
            await db.SaveChangesAsync(cancelacion);
        }
        catch (DbUpdateException error) when (
            error.InnerException is SqlException causa && Rechazo(causa) is { } rechazo)
        {
            throw rechazo;
        }
    }

    private Exception? Rechazo(SqlException error) =>
        error.EsDuplicado() ? Duplicado()
        : error.EsDeReferencia() ? ReferenciaInexistente()
        : null;
}

public static class ErroresDeSql
{
    private const int IndiceUnico = 2601;
    private const int RestriccionUnica = 2627;
    private const int LlaveForanea = 547;

    /// <summary>La tabla ya tiene un registro con ese valor único.</summary>
    public static bool EsDuplicado(this SqlException error) => error.Number is IndiceUnico or RestriccionUnica;

    /// <summary>El registro apunta a otro que no existe, u otros apuntan al que se borra.</summary>
    public static bool EsDeReferencia(this SqlException error) => error.Number == LlaveForanea;
}
