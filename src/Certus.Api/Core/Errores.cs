using Certus.Api.Modules.Auth.Domain;
using Certus.Api.Modules.Calendario.Domain;
using Certus.Api.Modules.Empleados.Domain;
using Certus.Api.Modules.Horarios.Domain;
using Certus.Api.Modules.Organizacion.Domain;
using Certus.Api.Modules.Perfiles.Domain;
using Certus.Api.Modules.Roles.Domain;
using Certus.Api.Modules.Usuarios.Domain;
using Certus.Api.Modules.Vacaciones.Domain;
using Certus.Api.Shared;
using Microsoft.AspNetCore.Diagnostics;

namespace Certus.Api.Core;

public sealed record RespuestaError(string Detail);

public sealed record RespuestaEntradaInvalida(IReadOnlyList<ErrorDeEntrada> Detail);

public static class Errores
{
    /// <summary>El log guarda la excepción; el cliente no debe ver detalles internos.</summary>
    public static void UseErroresEnJson(this WebApplication app) =>
        app.UseExceptionHandler(manejador => manejador.Run(contexto =>
            contexto.Response.WriteAsJsonAsync(new RespuestaError("Error interno del servidor"))));

    /// <summary>
    /// 404 y 405 en JSON. Va antes de la autorización, que respondería 401 a una ruta que no existe.
    /// </summary>
    public static void UseRutasInexistentes(this WebApplication app) =>
        app.Use(async (contexto, siguiente) =>
        {
            switch (contexto.GetEndpoint())
            {
                case RouteEndpoint:
                    await siguiente(contexto);
                    break;
                case { RequestDelegate: { } metodoNoPermitido }: // El que crea ASP.NET Core; agrega la cabecera Allow.
                    await metodoNoPermitido(contexto);
                    await contexto.Response.WriteAsJsonAsync(new RespuestaError("Method Not Allowed"));
                    break;
                default:
                    contexto.Response.StatusCode = StatusCodes.Status404NotFound;
                    await contexto.Response.WriteAsJsonAsync(new RespuestaError("Not Found"));
                    break;
            }
        });
}

/// <summary>Traduce las excepciones previstas. Toda excepción de dominio nueva se registra aquí; si no, responde 500.</summary>
public sealed class ManejadorDeExcepciones : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext contexto, Exception excepcion, CancellationToken cancelacion)
    {
        if (Estatus(excepcion) is not { } estatus)
        {
            return false;
        }

        if (excepcion is ContrasenaRepetidaException) // El contrato la informa como error del cuerpo.
        {
            excepcion = Entrada.CuerpoInvalido(excepcion.Message);
        }

        contexto.Response.StatusCode = estatus;
        await (excepcion is EntradaInvalidaException entrada
            ? contexto.Response.WriteAsJsonAsync(new RespuestaEntradaInvalida(entrada.Errores), cancelacion)
            : contexto.Response.WriteAsJsonAsync(new RespuestaError(excepcion.Message), cancelacion));
        return true;
    }

    private static int? Estatus(Exception excepcion) => excepcion switch
    {
        TokenInvalidoException or CredencialesInvalidasException => 401,
        AccesoDenegadoException or CambioReservadoException or EmpleadoFueraDeAlcanceException
            or ContrasenaIncorrectaException
            or AccionNoPermitidaException
            or HorarioPropioException => 403,
        FechaCalendarioNoEncontradaException
            or DepartamentoNoEncontradoException
            or PuestoNoEncontradoException
            or OficinaNoEncontradaException
            or JefaturaNoEncontradaException
            or EmpleadoJefeNoEncontradoException
            or PerfilNoEncontradoException
            or EmpleadoNoEncontradoException
            or UsuarioNoEncontradoException
            or RolNoEncontradoException
            or RolNoAsignadoException
            or EmpleadoSinRegistroException
            or CuentaInexistenteException
            or EmpleadoInexistenteException
            or SolicitudNoEncontradaException
            or MotivoNoEncontradoException
            or HorarioNoEncontradoException
            or AsignacionNoEncontradaException
            or CambioNoEncontradoException
            or PersonaNoEncontradaException
            or SolicitanteNoEncontradoException => 404,
        NombreRegistradoException
            or JefaturaRepetidaException
            or CatalogoEnUsoException
            or PerfilRepetidoException
            or PerfilEnUsoException
            or CodigoRepetidoException
            or EmpleadoConHistorialException
            or CorreoRegistradoException
            or RolRepetidoException
            or RolOriginalException
            or RolEnUsoException
            or UltimoRhException
            or CuentaExistenteException
            or EmpleadoInactivoException
            or LimitePermisoException
            or MotivoRepetidoException
            or HorarioRepetidoException
            or AsignacionEncimadaException
            or SaldoInsuficienteException
            or SolicitudEncimadaException
            or SolicitudNoDisponibleException => 409,
        EntradaInvalidaException
            or FechaCalendarioInvalidaException
            or PerfilReferenciaInexistenteException
            or EmpleadoReferenciaInexistenteException
            or RolBaseInvalidoException
            or PermisosInvalidosException
            or EmpleadoSinCorreoException
            or CorreoInvalidoException
            or ContrasenaRepetidaException
            or DatosIncompletosException
            or VacacionesInvalidasException
            or HorarioInvalidoException => 422,
        DemasiadosIntentosException => 429,
        BadHttpRequestException error => error.StatusCode, // por ejemplo, 413 si el cuerpo es demasiado grande
        _ => null,
    };
}
