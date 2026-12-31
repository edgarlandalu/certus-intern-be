using Certus.Api.Modules.Horarios.Application;
using Certus.Api.Modules.Horarios.Domain;
using Certus.Api.Shared;

namespace Certus.Api.Modules.Horarios.Presentation;

/// <param name="Empleados">De 1 a 100 personas.</param>
/// <param name="Hasta">Último día. Sin él, el horario es fijo.</param>
/// <param name="Acuerdo">Dónde consta el acuerdo con la persona, como una cláusula de su contrato.</param>
public sealed record AsignarHorarioRequest(
    Guid IdHorario,
    IReadOnlyList<Guid> Empleados,
    DateOnly Desde,
    string Motivo,
    DateOnly? Hasta = null,
    string? Acuerdo = null);

public sealed record MoverFinalRequest(DateOnly Hasta);

public sealed record BorrarRequest(string Motivo);

/// <param name="Descansa">Si es true no se envían horas; si es false, son obligatorias.</param>
public sealed record CambiarDiaRequest(
    bool Descansa,
    string Motivo,
    string? Entrada = null,
    string? Salida = null,
    int? MinutosDescanso = null,
    bool? DescansoCuenta = null);

public static class AsignacionesEntrada
{
    private const int MaximoTexto = 255;
    private const int MaximoPersonas = 100;

    /// <returns>También los nombres de los campos enviados, para la auditoría.</returns>
    public static async Task<(NuevaAsignacion Asignacion, string[] Enviados)> LeerAsignacion(
        HttpRequest peticion, CancellationToken cancelacion)
    {
        string[] campos = ["id_horario", "empleados", "desde", "hasta", "motivo", "acuerdo"];
        var entrada = await Entrada.DelCuerpo(peticion, cancelacion);
        var idHorario = entrada.Id("id_horario", obligatorio: true);
        var empleados = entrada.Ids("empleados", 1, MaximoPersonas);
        var desde = entrada.Fecha("desde", obligatorio: true);
        var hasta = entrada.Fecha("hasta");
        var motivo = entrada.Texto("motivo", MaximoTexto, minimo: 1, obligatorio: true);
        var acuerdo = entrada.Texto("acuerdo", MaximoTexto);
        entrada.SoloCampos(campos);
        entrada.Validar();
        return (
            new NuevaAsignacion(idHorario!.Value, empleados!, desde!.Value, hasta, motivo!, acuerdo),
            [.. campos.Where(entrada.Tiene)]);
    }

    public static async Task<DateOnly> LeerFinal(HttpRequest peticion, CancellationToken cancelacion)
    {
        var entrada = await Entrada.DelCuerpo(peticion, cancelacion);
        var hasta = entrada.Fecha("hasta", obligatorio: true);
        entrada.SoloCampos("hasta");
        entrada.Validar();
        return hasta!.Value;
    }

    public static async Task<string> LeerMotivoDeBorrado(HttpRequest peticion, CancellationToken cancelacion)
    {
        var entrada = await Entrada.DelCuerpo(peticion, cancelacion);
        var motivo = entrada.Texto("motivo", MaximoTexto, minimo: 1, obligatorio: true);
        entrada.SoloCampos("motivo");
        entrada.Validar();
        return motivo!;
    }

    public static (Guid IdEmpleado, DateOnly Fecha) LeerRutaDeDia(string idEmpleado, string fecha)
    {
        var entrada = Entrada.DeParametros();
        var ruta = (entrada.ParametroId("id_empleado", idEmpleado), entrada.FechaDeRuta("fecha", fecha));
        entrada.Validar();
        return ruta;
    }

    public static async Task<(CambioDeDia Cambio, string Motivo, string[] Enviados)> LeerCambio(
        DateOnly fecha, HttpRequest peticion, CancellationToken cancelacion)
    {
        var entrada = await Entrada.DelCuerpo(peticion, cancelacion);
        var descansa = entrada.Booleano("descansa", obligatorio: true);
        var motivo = entrada.Texto("motivo", MaximoTexto, minimo: 1, obligatorio: true);
        string[] campos = ["descansa", "motivo"];
        var jornada = descansa is false ? HorariosEntrada.LeerJornada(entrada) : null;
        if (descansa is not true)
        {
            campos = [.. campos, .. HorariosEntrada.CamposDeJornada];
        }

        entrada.SoloCampos(campos);
        entrada.Validar();
        return (new CambioDeDia(fecha, jornada?.Validada()), motivo!, campos);
    }
}
