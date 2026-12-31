using System.Globalization;
using Certus.Api.Modules.Horarios.Domain;

namespace Certus.Api.Modules.Horarios.Application;

public static class TextoDeAviso
{
    private static readonly CultureInfo Mexico = CultureInfo.GetCultureInfo("es-MX");

    public static string De(Aviso aviso) => aviso.Tipo switch
    {
        TipoAviso.JORNADA_LARGA =>
            $"El {aviso.Fecha.ToString("dddd", Mexico)} pasa del máximo de un día: 8 horas diurnas, 7.5 mixtas o 7 nocturnas",
        TipoAviso.DOMINGO => "Trabajar en domingo da derecho a una prima de al menos 25 %",
        TipoAviso.DESCANSO_OFICIAL => $"El {aviso.Fecha.ToString("dd/MM/yyyy", Mexico)} es descanso oficial",
        _ => Excedera(aviso.Fecha.AddDays(6).Year + 1),
    };

    private static string Excedera(int anio) =>
        $"En {anio} pasará del máximo semanal, que será de {LimitesDeJornada.MaximoSemanal(anio) / 60} horas";
}
