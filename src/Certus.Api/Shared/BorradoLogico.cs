using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Certus.Api.Shared;

/// <summary>Quién borró algo, cuándo y, donde se guarda, por qué.</summary>
/// <param name="IdAutor">El empleado que lo borró.</param>
public sealed record Borrado(Guid IdAutor, DateTimeOffset Fecha, string? Motivo = null);

/// <summary>Lo borrado se conserva en la tabla con estatus 0, y ninguna consulta lo devuelve.</summary>
public static class BorradoLogico
{
    /// <summary>Condición para los índices únicos: lo borrado no impide volver a usar sus valores.</summary>
    public const string SoloActivos = "[estatus] = 1";

    private const string Estatus = "Estatus";
    private const string BorradoEn = "BorradoEn";
    private const string IdBorradoPor = "IdBorradoPor";
    private const string MotivoBorrado = "MotivoBorrado";

    public static void ConBorradoLogico<T>(this EntityTypeBuilder<T> tabla, Type empleado, bool conMotivo = false)
        where T : class
    {
        // Con false como centinela, una fila nueva toma el 1 de la base.
        tabla.Property<bool>(Estatus).HasColumnName("estatus").HasDefaultValue(true).HasSentinel(false);
        tabla.Property<DateTimeOffset?>(BorradoEn).HasColumnName("borrado_en");
        tabla.Property<Guid?>(IdBorradoPor).HasColumnName("id_borrado_por");
        tabla.Referencia(empleado, IdBorradoPor);
        if (conMotivo)
        {
            tabla.Property<string?>(MotivoBorrado).HasColumnName("motivo_borrado").HasMaxLength(255).IsUnicode(false);
        }

        tabla.HasQueryFilter(fila => EF.Property<bool>(fila, Estatus));
    }

    /// <returns>Cuántas filas se borraron.</returns>
    public static Task<int> Borrar<T>(this IQueryable<T> filas, Borrado borrado, CancellationToken cancelacion)
        where T : class =>
        filas.ExecuteUpdateAsync(
            fila =>
            {
                fila.SetProperty(f => EF.Property<bool>(f, Estatus), false);
                fila.SetProperty(f => EF.Property<DateTimeOffset?>(f, BorradoEn), borrado.Fecha);
                fila.SetProperty(f => EF.Property<Guid?>(f, IdBorradoPor), borrado.IdAutor);
                if (borrado.Motivo is not null)
                {
                    fila.SetProperty(f => EF.Property<string?>(f, MotivoBorrado), borrado.Motivo);
                }
            },
            cancelacion);
}
