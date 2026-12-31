using Certus.Api.Modules.Vacaciones.Application;
using Certus.Api.Modules.Vacaciones.Domain;
using Certus.Api.Shared;

namespace Certus.Api.Modules.Vacaciones.Presentation;

/// <param name="FechaFin">Último día, inclusive.</param>
/// <param name="IdMotivo">Motivo del permiso; sin él, la solicitud es de vacaciones.</param>
public sealed record SolicitarRequest(
    DateOnly FechaInicio, DateOnly FechaFin, string? Comentario = null, Guid? IdMotivo = null);

public sealed record RechazarRequest(string Motivo);

/// <param name="AnioServicio">Año de servicio cumplido que se corrige.</param>
/// <param name="Dias">Negativo para descontar días ya tomados.</param>
public sealed record AjustarSaldoRequest(Guid IdEmpleado, int AnioServicio, int Dias, string Motivo);

/// <param name="ConGoce">No se puede cambiar después.</param>
public sealed record CrearMotivoRequest(string Nombre, bool ConGoce);

public sealed record EditarMotivoRequest(string? Nombre = null, bool? Activo = null);

/// <param name="Periodo">SEMESTRAL: enero a junio y julio a diciembre.</param>
/// <param name="DiasPorPeriodo">Null: sin tope.</param>
/// <param name="DiasPorSolicitud">Null: sin tope.</param>
public sealed record GuardarTopeRequest(
    PeriodoTope Periodo, int? DiasPorPeriodo = null, int? DiasPorSolicitud = null);

public static class VacacionesEntrada
{
    private const int MaximoTexto = 255;
    private const int MaximoNombre = 100;
    private const int MaximoDias = 366;
    private const int MaximoAnioServicio = 100;

    public static async Task<NuevaSolicitud> LeerSolicitud(HttpRequest peticion, CancellationToken cancelacion)
    {
        var entrada = await Entrada.DelCuerpo(peticion, cancelacion);
        var inicio = entrada.Fecha("fecha_inicio", obligatorio: true);
        var fin = entrada.Fecha("fecha_fin", obligatorio: true);
        var comentario = entrada.Texto("comentario", MaximoTexto);
        var idMotivo = entrada.Id("id_motivo");
        entrada.Validar();
        return new NuevaSolicitud(new PeriodoSolicitado(inicio!.Value, fin!.Value), comentario, idMotivo);
    }

    public static PeriodoSolicitado LeerPeriodo(string? desde, string? hasta)
    {
        var entrada = Entrada.DeParametros();
        var periodo = new PeriodoSolicitado(
            entrada.ParametroFecha("desde", desde), entrada.ParametroFecha("hasta", hasta));
        entrada.Validar();
        return periodo;
    }

    public static async Task<string> LeerRechazo(HttpRequest peticion, CancellationToken cancelacion)
    {
        var entrada = await Entrada.DelCuerpo(peticion, cancelacion);
        var motivo = entrada.Texto("motivo", MaximoTexto, minimo: 1, obligatorio: true);
        entrada.Validar();
        return motivo!;
    }

    public static async Task<Ajuste> LeerAjuste(HttpRequest peticion, CancellationToken cancelacion)
    {
        var entrada = await Entrada.DelCuerpo(peticion, cancelacion);
        var idEmpleado = entrada.Id("id_empleado", obligatorio: true);
        var anio = entrada.Entero("anio_servicio", 1, MaximoAnioServicio, obligatorio: true);
        var dias = entrada.Entero("dias", -MaximoDias, MaximoDias, obligatorio: true);
        var motivo = entrada.Texto("motivo", MaximoTexto, minimo: 1, obligatorio: true);
        entrada.Validar();
        return new Ajuste(idEmpleado!.Value, anio!.Value, dias!.Value, motivo!);
    }

    public static (FiltroSolicitudes Filtro, Pagina Pagina) LeerFiltro(
        string? limit,
        string? offset,
        string? estatus,
        string? desde,
        string? hasta,
        string? idEmpleado,
        string? buscar,
        string? tipo)
    {
        var entrada = Entrada.DeParametros();
        var pagina = entrada.ParametrosDePagina(limit, offset);
        var filtro = new FiltroSolicitudes(
            Estatus: entrada.ParametroOpcion<EstatusSolicitud>("estatus", estatus),
            Desde: entrada.ParametroFechaOpcional("desde", desde),
            Hasta: entrada.ParametroFechaOpcional("hasta", hasta),
            IdEmpleado: entrada.ParametroIdOpcional("id_empleado", idEmpleado),
            Buscar: entrada.ParametroBuscar(buscar),
            Tipo: entrada.ParametroOpcion<TipoSolicitud>("tipo", tipo));
        entrada.Validar();
        return (filtro, pagina);
    }

    public static async Task<CrearMotivoRequest> LeerMotivo(HttpRequest peticion, CancellationToken cancelacion)
    {
        var entrada = await Entrada.DelCuerpo(peticion, cancelacion);
        var nombre = entrada.Texto("nombre", MaximoNombre, minimo: 1, obligatorio: true);
        var conGoce = entrada.Booleano("con_goce", obligatorio: true);
        entrada.SoloCampos("nombre", "con_goce");
        entrada.Validar();
        return new CrearMotivoRequest(nombre!, conGoce!.Value);
    }

    public static async Task<EditarMotivoRequest> LeerCambiosDeMotivo(
        HttpRequest peticion, CancellationToken cancelacion)
    {
        var entrada = await Entrada.DelCuerpo(peticion, cancelacion);
        var nombre = entrada.Texto("nombre", MaximoNombre, minimo: 1);
        var activo = entrada.Booleano("activo");
        entrada.SoloCampos("nombre", "activo");
        entrada.ValidarCambios(noNulos: ["nombre", "activo"], opcionales: []);
        return new EditarMotivoRequest(nombre, activo);
    }

    public static (Guid IdMotivo, int Anio) LeerRutaDeTope(string idMotivo, string anio)
    {
        var entrada = Entrada.DeParametros();
        var ruta = (entrada.ParametroId("id_motivo", idMotivo), entrada.EnteroDeRuta("anio", anio, 2000, 2100));
        entrada.Validar();
        return ruta;
    }

    public static async Task<TopePermiso> LeerTope(int anio, HttpRequest peticion, CancellationToken cancelacion)
    {
        var entrada = await Entrada.DelCuerpo(peticion, cancelacion);
        var periodo = entrada.Opcion<PeriodoTope>("periodo", obligatorio: true);
        var porPeriodo = entrada.Entero("dias_por_periodo", 1, MaximoDias);
        var porSolicitud = entrada.Entero("dias_por_solicitud", 1, MaximoDias);
        entrada.SoloCampos("periodo", "dias_por_periodo", "dias_por_solicitud");
        entrada.Validar();
        return new TopePermiso(anio, periodo!.Value, porPeriodo, porSolicitud);
    }
}
