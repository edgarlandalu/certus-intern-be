using Certus.Api.Modules.Horarios.Application;
using Certus.Api.Modules.Horarios.Domain;
using Certus.Api.Shared;

namespace Certus.Api.Modules.Horarios.Presentation;

/// <param name="Desde">Puede ser pasada, para quien ya trabajaba así.</param>
/// <param name="Dias">De 1 a 7. Un día que no aparece es de descanso.</param>
public sealed record CrearHorarioRequest(string Nombre, DateOnly Desde, IReadOnlyList<DiaDto> Dias);

public sealed record EditarHorarioRequest(string? Nombre = null, bool? Activo = null);

/// <param name="Dias">Todos los días de trabajo de la semana, también los que no cambian.</param>
public sealed record CambiarDiasRequest(IReadOnlyList<DiaDto> Dias);

public static class HorariosEntrada
{
    private const int MaximoNombre = 100;
    private const int DiasPorSemana = 7;
    private const int MinutosPorDia = 24 * 60;

    private sealed record DiaLeido(int? Dia, TimeOnly? Entrada, TimeOnly? Salida, int? MinutosDescanso, bool? DescansoCuenta);

    public static async Task<(string Nombre, DiasDeHorario Dias)> LeerHorario(
        HttpRequest peticion, CancellationToken cancelacion)
    {
        var entrada = await Entrada.DelCuerpo(peticion, cancelacion);
        var nombre = entrada.Texto("nombre", MaximoNombre, minimo: 1, obligatorio: true);
        var desde = entrada.Fecha("desde", obligatorio: true);
        var dias = LeerDias(entrada);
        entrada.SoloCampos("nombre", "desde", "dias");
        entrada.Validar();
        return (nombre!, Dias(desde!.Value, dias!));
    }

    public static async Task<EditarHorarioRequest> LeerCambios(HttpRequest peticion, CancellationToken cancelacion)
    {
        var entrada = await Entrada.DelCuerpo(peticion, cancelacion);
        var nombre = entrada.Texto("nombre", MaximoNombre, minimo: 1);
        var activo = entrada.Booleano("activo");
        entrada.SoloCampos("nombre", "activo");
        entrada.ValidarCambios(noNulos: ["nombre", "activo"], opcionales: []);
        return new EditarHorarioRequest(nombre, activo);
    }

    public static (Guid IdHorario, DateOnly Desde) LeerRutaDeDias(string idHorario, string desde)
    {
        var entrada = Entrada.DeParametros();
        var ruta = (entrada.ParametroId("id_horario", idHorario), entrada.FechaDeRuta("desde", desde));
        entrada.Validar();
        return ruta;
    }

    public static async Task<DiasDeHorario> LeerDias(
        DateOnly desde, HttpRequest peticion, CancellationToken cancelacion)
    {
        var entrada = await Entrada.DelCuerpo(peticion, cancelacion);
        var dias = LeerDias(entrada);
        entrada.SoloCampos("dias");
        entrada.Validar();
        return Dias(desde, dias!);
    }

    public static int LeerAnio(string? anio)
    {
        var entrada = Entrada.DeParametros();
        var leido = entrada.ParametroEntero("anio", anio, 2000, 2100);
        entrada.Validar();
        return leido;
    }

    private static IReadOnlyList<DiaLeido>? LeerDias(Entrada entrada) =>
        entrada.Lista("dias", 1, DiasPorSemana, dia =>
        {
            var leido = new DiaLeido(
                dia.Entero("dia", 1, DiasPorSemana, obligatorio: true),
                dia.Hora("entrada", obligatorio: true),
                dia.Hora("salida", obligatorio: true),
                dia.Entero("minutos_descanso", 0, MinutosPorDia, obligatorio: true),
                dia.Booleano("descanso_cuenta", obligatorio: true));
            dia.SoloCampos("dia", "entrada", "salida", "minutos_descanso", "descanso_cuenta");
            return leido;
        });

    private static DiasDeHorario Dias(DateOnly desde, IReadOnlyList<DiaLeido> dias)
    {
        if (dias.DistinctBy(dia => dia.Dia).Count() < dias.Count)
        {
            throw Entrada.CuerpoInvalido("Un día no puede repetirse");
        }

        return new DiasDeHorario(desde, dias.ToDictionary(
            dia => DiaDeLaSemana.De(dia.Dia!.Value),
            dia => new Jornada(
                dia.Entrada!.Value, dia.Salida!.Value, dia.MinutosDescanso!.Value, dia.DescansoCuenta!.Value)));
    }
}
