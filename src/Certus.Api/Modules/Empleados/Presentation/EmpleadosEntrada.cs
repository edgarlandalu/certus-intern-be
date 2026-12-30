using Certus.Api.Modules.Empleados.Application;
using Certus.Api.Modules.Empleados.Domain;
using Certus.Api.Shared;

namespace Certus.Api.Modules.Empleados.Presentation;

/// <summary>Únicos valores que se aceptan; los nombres son los que guarda la base.</summary>
public enum EstatusEmpleado
{
    A,
    I,
}

/// <summary>Documenta en Swagger el cuerpo al crear y al editar; todo es opcional.</summary>
public sealed record EmpleadoRequest(
    string? Codigo = null,
    string? Credencial = null,
    string? Paterno = null,
    string? Materno = null,
    string? Nombre = null,
    EstatusEmpleado? Estatus = null,
    string? Genero = null,
    DateOnly? FechaNacimiento = null,
    DateTime? Alta = null,
    DateTime? AltaImss = null,
    DateTime? Baja = null,
    DateTime? BajaImss = null,
    string? Email = null,
    string? CorreoEmpresarial = null,
    string? CorreoPersonal = null,
    string? Imagen = null,
    Guid? IdDepartamento = null,
    Guid? IdPuesto = null,
    Guid? IdOficina = null,
    short? Contrato = null,
    Guid? IdPerfil = null);

public static class EmpleadosEntrada
{
    private const int MaximoNombre = 50;
    private const int MaximoCorreo = 150;

    private static readonly string[] Campos =
    [
        "codigo", "credencial", "paterno", "materno", "nombre", "estatus", "genero", "fecha_nacimiento", "alta",
        "alta_imss", "baja", "baja_imss", "email", "correo_empresarial", "correo_personal", "imagen",
        "id_departamento", "id_puesto", "id_oficina", "contrato", "id_perfil",
    ];

    /// <returns>Los datos y los nombres de los campos enviados, para la auditoría.</returns>
    public static async Task<(CambiosEmpleado Datos, string[] Enviados)> LeerAlta(
        HttpRequest peticion, TimeProvider reloj, CancellationToken cancelacion)
    {
        var entrada = await Entrada.DelCuerpo(peticion, cancelacion);
        var datos = Leer(entrada, reloj.Hoy());
        entrada.Validar();
        return (datos, Enviados(entrada));
    }

    /// <inheritdoc cref="LeerAlta"/>
    public static async Task<(CambiosEmpleado Datos, string[] Enviados)> LeerCambios(
        HttpRequest peticion, TimeProvider reloj, CancellationToken cancelacion)
    {
        var entrada = await Entrada.DelCuerpo(peticion, cancelacion);
        var datos = Leer(entrada, reloj.Hoy());
        entrada.ValidarCambios(noNulos: [], opcionales: Campos);
        return (datos, Enviados(entrada));
    }

    public static (FiltroEmpleados Filtro, Pagina Pagina) LeerFiltro(
        string? limit, string? offset, string? buscar, string? estatus, string? idDepartamento)
    {
        var entrada = Entrada.DeParametros();
        var pagina = entrada.ParametrosDePagina(limit, offset);
        var filtro = new FiltroEmpleados(
            entrada.ParametroBuscar(buscar),
            entrada.ParametroOpcion<EstatusEmpleado>("estatus", estatus)?.ToString(),
            entrada.ParametroIdOpcional("id_departamento", idDepartamento));
        entrada.Validar();
        return (filtro, pagina);
    }

    private static CambiosEmpleado Leer(Entrada entrada, DateOnly hoy)
    {
        return new CambiosEmpleado
        {
            Codigo = Texto("codigo", 10),
            Credencial = Texto("credencial", 15),
            Paterno = Texto("paterno", MaximoNombre),
            Materno = Texto("materno", MaximoNombre),
            Nombre = Texto("nombre", MaximoNombre),
            Estatus = entrada.Enviado("estatus", entrada.Opcion<EstatusEmpleado>("estatus")?.ToString()),
            Genero = Texto("genero", 1),
            FechaNacimiento = entrada.Enviado("fecha_nacimiento", entrada.Fecha("fecha_nacimiento", anteriorA: hoy)),
            Alta = FechaHora("alta"),
            AltaImss = FechaHora("alta_imss"),
            Baja = FechaHora("baja"),
            BajaImss = FechaHora("baja_imss"),
            Email = Texto("email", MaximoCorreo),
            CorreoEmpresarial = Texto("correo_empresarial", MaximoCorreo),
            CorreoPersonal = Texto("correo_personal", MaximoCorreo),
            Imagen = Texto("imagen", 500),
            IdDepartamento = Id("id_departamento"),
            IdPuesto = Id("id_puesto"),
            IdOficina = Id("id_oficina"),
            Contrato = entrada.Enviado("contrato", (short?)entrada.Entero("contrato", short.MinValue, short.MaxValue)),
            IdPerfil = Id("id_perfil"),
        };

        // Python guarda estos textos tal como llegan, con sus espacios.
        Campo<string?>? Texto(string campo, int maximo) =>
            entrada.Enviado(campo, entrada.Texto(campo, maximo, recortar: false));

        Campo<DateTimeOffset?>? FechaHora(string campo) => entrada.Enviado(campo, entrada.FechaHora(campo));

        Campo<Guid?>? Id(string campo) => entrada.Enviado(campo, entrada.Id(campo));
    }

    private static string[] Enviados(Entrada entrada) => [.. Campos.Where(entrada.Tiene)];
}
