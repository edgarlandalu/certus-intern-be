using Certus.Api.Modules.Calendario.Application;
using Certus.Api.Modules.Calendario.Domain;
using Certus.Api.Shared;

namespace Certus.Api.Modules.Calendario.Presentation;

/// <summary>Documenta en Swagger el cuerpo de un PATCH: se envían solo los campos que cambian.</summary>
public sealed record EditarFechaRequest(
    string? Titulo = null, DateOnly? Fecha = null, TipoFecha? Tipo = null, string? Descripcion = null);

public static class CalendarioEntrada
{
    private const int MaximoTitulo = 100;
    private const int MaximoDescripcion = 1000;

    public static async Task<DatosFecha> LeerDatos(HttpRequest peticion, CancellationToken cancelacion)
    {
        var entrada = await Entrada.DelCuerpo(peticion, cancelacion);
        var titulo = entrada.Texto("titulo", MaximoTitulo, minimo: 1, obligatorio: true);
        var fecha = entrada.Fecha("fecha", obligatorio: true);
        var tipo = entrada.Opcion<TipoFecha>("tipo", obligatorio: true);
        var descripcion = entrada.Texto("descripcion", MaximoDescripcion);
        entrada.Validar();
        return new DatosFecha(titulo!, fecha!.Value, tipo!.Value, descripcion);
    }

    public static async Task<CambiosFecha> LeerCambios(HttpRequest peticion, CancellationToken cancelacion)
    {
        var entrada = await Entrada.DelCuerpo(peticion, cancelacion);
        var titulo = entrada.Texto("titulo", MaximoTitulo, minimo: 1);
        var fecha = entrada.Fecha("fecha");
        var tipo = entrada.Opcion<TipoFecha>("tipo");
        var descripcion = entrada.Texto("descripcion", MaximoDescripcion);
        entrada.ValidarCambios(noNulos: ["titulo", "fecha", "tipo"], opcionales: ["descripcion"]);
        return new CambiosFecha(
            titulo, fecha, tipo, entrada.Tiene("descripcion") ? new Campo<string?>(descripcion) : null);
    }

    public static Guid LeerId(string valor)
    {
        var entrada = Entrada.DeParametros();
        var id = entrada.ParametroId("id_fecha", valor);
        entrada.Validar();
        return id;
    }
}
