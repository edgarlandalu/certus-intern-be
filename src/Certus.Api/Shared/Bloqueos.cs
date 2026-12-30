using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Query;

namespace Certus.Api.Shared;

public static class Bloqueos
{
    /// <summary>
    /// Hace esperar a quien bloquee las mismas filas, también en Python, hasta que termine la transacción. Se llama
    /// antes de leer lo que protege.
    /// </summary>
    /// <param name="mismoValor">Reescribe una columna con su propio valor.</param>
    /// <returns>false si ninguna fila cumple la condición.</returns>
    public static async Task<bool> Bloquear<T>(
        this CertusDbContext db,
        Expression<Func<T, bool>> condicion,
        Action<UpdateSettersBuilder<T>> mismoValor,
        CancellationToken cancelacion) where T : class
    {
        if (db.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException("Sin una transacción, el bloqueo se libera antes de guardar");
        }

        return await db.Set<T>().Where(condicion).ExecuteUpdateAsync(mismoValor, cancelacion) > 0;
    }
}
