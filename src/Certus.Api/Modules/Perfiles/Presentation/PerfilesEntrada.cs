using Certus.Api.Modules.Perfiles.Application;
using Certus.Api.Shared;

namespace Certus.Api.Modules.Perfiles.Presentation;

/// <summary>Documenta en Swagger el cuerpo de un PATCH: se envían solo los campos que cambian.</summary>
public sealed record EditarPerfilRequest(
    string? Nombre = null,
    Guid? IdDepartamento = null,
    Guid? IdPuesto = null,
    Guid? IdOficina = null,
    string? Estatus = null);

public static class PerfilesEntrada
{
    private const int MaximoNombre = 100;
    private const int MaximoEstatus = 1;

    public static async Task<DatosPerfil> LeerPerfil(HttpRequest peticion, CancellationToken cancelacion)
    {
        var entrada = await Entrada.DelCuerpo(peticion, cancelacion);
        var nombre = entrada.Texto("nombre", MaximoNombre, minimo: 1, obligatorio: true);
        var departamento = entrada.Id("id_departamento");
        var puesto = entrada.Id("id_puesto");
        var oficina = entrada.Id("id_oficina");
        var estatus = entrada.Texto("estatus", MaximoEstatus);
        entrada.Validar();
        return new DatosPerfil(nombre!, departamento, puesto, oficina, estatus);
    }

    public static async Task<CambiosPerfil> LeerCambiosPerfil(HttpRequest peticion, CancellationToken cancelacion)
    {
        var entrada = await Entrada.DelCuerpo(peticion, cancelacion);
        var nombre = entrada.Texto("nombre", MaximoNombre, minimo: 1);
        var departamento = Enviado(entrada, "id_departamento", entrada.Id("id_departamento"));
        var puesto = Enviado(entrada, "id_puesto", entrada.Id("id_puesto"));
        var oficina = Enviado(entrada, "id_oficina", entrada.Id("id_oficina"));
        var estatus = Enviado(entrada, "estatus", entrada.Texto("estatus", MaximoEstatus));
        entrada.ValidarCambios(
            noNulos: ["nombre"], opcionales: ["id_departamento", "id_puesto", "id_oficina", "estatus"]);
        return new CambiosPerfil(nombre, departamento, puesto, oficina, estatus);
    }

    private static Campo<T>? Enviado<T>(Entrada entrada, string campo, T valor) =>
        entrada.Tiene(campo) ? new Campo<T>(valor) : null;
}
