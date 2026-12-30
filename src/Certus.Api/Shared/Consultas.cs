using System.Globalization;
using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Query;

namespace Certus.Api.Shared;

public static class Consultas
{
    private const string Escape = "/";

    // Ni la base ni LIKE ignoran los acentos por sí solos.
    private static readonly Expression<Func<string, string>> SinAcentos = texto => texto
        .Replace("á", "a").Replace("é", "e").Replace("í", "i").Replace("ó", "o").Replace("ú", "u")
        .Replace("ü", "u").Replace("ñ", "n")
        .Replace("Á", "a").Replace("É", "e").Replace("Í", "i").Replace("Ó", "o").Replace("Ú", "u")
        .Replace("Ü", "u").Replace("Ñ", "n")
        .ToLower();

    /// <param name="ordenada">Con un orden único; si no, una fila podría repetirse en dos páginas.</param>
    public static async Task<Listado<T>> Paginar<T>(
        this IOrderedQueryable<T> ordenada, Pagina pagina, CancellationToken cancelacion)
    {
        var filas = ordenada.Skip(pagina.Desde);
        var registros = await (pagina.Limite is { } limite ? filas.Take(limite) : filas).ToListAsync(cancelacion);
        var total = pagina == new Pagina() ? registros.Count : await ordenada.CountAsync(cancelacion);
        return new Listado<T>(registros, total);
    }

    /// <summary>Filas cuyo texto tiene todas las palabras, en cualquier orden y sin distinguir acentos.</summary>
    public static IQueryable<T> ConPalabras<T>(
        this IQueryable<T> consulta, string buscado, Expression<Func<T, string>> texto)
    {
        var comparable = Aplicar(SinAcentos, texto.Body);
        foreach (var palabra in Palabras(buscado))
        {
            var patron = $"%{Literal(palabra)}%";
            Expression<Func<string, bool>> contiene = valor => EF.Functions.Like(valor, patron, Escape);
            consulta = consulta.Where(Expression.Lambda<Func<T, bool>>(Aplicar(contiene, comparable), texto.Parameters));
        }

        return consulta;
    }

    private static string[] Palabras(string texto)
    {
        var letras = texto.Normalize(System.Text.NormalizationForm.FormD)
            .Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark);
        return string.Concat(letras).ToLowerInvariant().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
    }

    /// <summary>Los comodines de LIKE se buscan como cualquier otro carácter.</summary>
    private static string Literal(string palabra) =>
        new[] { Escape, "%", "_", "[" }.Aggregate(palabra, (texto, comodin) => texto.Replace(comodin, Escape + comodin));

    private static Expression Aplicar<TEntrada, TSalida>(Expression<Func<TEntrada, TSalida>> funcion, Expression valor) =>
        ReplacingExpressionVisitor.Replace(funcion.Parameters[0], valor, funcion.Body);
}
