using Certus.Api.Modules.Organizacion.Application;
using Certus.Api.Shared;

namespace Certus.Api.Modules.Organizacion.Presentation;

/// <summary>Documentan en Swagger el cuerpo de un PATCH: se envían solo los campos que cambian.</summary>
public sealed record EditarDepartamentoRequest(string? Nombre = null, string? Descripcion = null);

public sealed record EditarPuestoRequest(string? Nombre = null, int? Nivel = null, string? Descripcion = null);

public static class OrganizacionEntrada
{
    private const int MaximoNombre = 100;
    private const int MaximoDescripcion = 255;
    private const int MaximoNivel = 1000;

    public static async Task<DatosDepartamento> LeerDepartamento(HttpRequest peticion, CancellationToken cancelacion)
    {
        var entrada = await Entrada.DelCuerpo(peticion, cancelacion);
        var nombre = Nombre(entrada, obligatorio: true);
        var descripcion = Descripcion(entrada);
        entrada.Validar();
        return new DatosDepartamento(nombre!, descripcion);
    }

    public static async Task<CambiosDepartamento> LeerCambiosDepartamento(
        HttpRequest peticion, CancellationToken cancelacion)
    {
        var entrada = await Entrada.DelCuerpo(peticion, cancelacion);
        var nombre = Nombre(entrada);
        var descripcion = Descripcion(entrada);
        entrada.ValidarCambios(noNulos: ["nombre"], opcionales: ["descripcion"]);
        return new CambiosDepartamento(nombre, DescripcionEnviada(entrada, descripcion));
    }

    public static async Task<DatosPuesto> LeerPuesto(HttpRequest peticion, CancellationToken cancelacion)
    {
        var entrada = await Entrada.DelCuerpo(peticion, cancelacion);
        var nombre = Nombre(entrada, obligatorio: true);
        var nivel = entrada.Entero("nivel", minimo: 1, MaximoNivel, obligatorio: true);
        var descripcion = Descripcion(entrada);
        entrada.Validar();
        return new DatosPuesto(nombre!, nivel!.Value, descripcion);
    }

    public static async Task<CambiosPuesto> LeerCambiosPuesto(HttpRequest peticion, CancellationToken cancelacion)
    {
        var entrada = await Entrada.DelCuerpo(peticion, cancelacion);
        var nombre = Nombre(entrada);
        var nivel = entrada.Entero("nivel", minimo: 1, MaximoNivel);
        var descripcion = Descripcion(entrada);
        entrada.ValidarCambios(noNulos: ["nombre", "nivel"], opcionales: ["descripcion"]);
        return new CambiosPuesto(nombre, nivel, DescripcionEnviada(entrada, descripcion));
    }

    /// <summary>Sirve para crear y para editar: el nombre es lo único que se envía.</summary>
    public static async Task<DatosOficina> LeerOficina(HttpRequest peticion, CancellationToken cancelacion)
    {
        var entrada = await Entrada.DelCuerpo(peticion, cancelacion);
        var nombre = Nombre(entrada, obligatorio: true);
        entrada.Validar();
        return new DatosOficina(nombre!);
    }

    public static async Task<DatosJefatura> LeerJefatura(HttpRequest peticion, CancellationToken cancelacion)
    {
        var entrada = await Entrada.DelCuerpo(peticion, cancelacion);
        var departamento = entrada.Id("id_departamento", obligatorio: true);
        var puesto = entrada.Id("id_puesto", obligatorio: true);
        var superior = entrada.Id("id_departamento_responde");
        var empleado = entrada.Id("id_empleado");
        entrada.Validar();
        return new DatosJefatura(departamento!.Value, puesto!.Value, superior, empleado);
    }

    private static string? Nombre(Entrada entrada, bool obligatorio = false) =>
        entrada.Texto("nombre", MaximoNombre, minimo: 1, obligatorio);

    private static string? Descripcion(Entrada entrada) => entrada.Texto("descripcion", MaximoDescripcion);

    private static Campo<string?>? DescripcionEnviada(Entrada entrada, string? descripcion) =>
        entrada.Tiene("descripcion") ? new Campo<string?>(descripcion) : null;
}
