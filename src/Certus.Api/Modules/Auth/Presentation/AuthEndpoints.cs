using System.Security.Claims;
using Certus.Api.Core;
using Certus.Api.Modules.Auditoria.Domain;
using Certus.Api.Modules.Auditoria.Presentation;
using Certus.Api.Modules.Auth.Application;
using Certus.Api.Modules.Auth.Domain;
using Certus.Api.Modules.Auth.Infrastructure;
using Certus.Api.Modules.Roles.Domain;
using Certus.Api.Modules.Roles.Presentation;
using Certus.Api.Shared;

namespace Certus.Api.Modules.Auth.Presentation;

public static class AuthEndpoints
{
    public static void AddAuth(this IServiceCollection servicios)
    {
        servicios.AddScoped<ICuentas, Cuentas>();
        servicios.AddScoped<ICuentasRestablecibles, Cuentas>();
        servicios.AddScoped<IAltaDeCuentas, Cuentas>();
        servicios.AddScoped<IAperturaDeSesiones, Sesiones>();
        servicios.AddScoped<ICierreDeSesiones, Sesiones>();
        servicios.AddScoped<IIntentosDeEntrar, IntentosDeEntrar>();
        servicios.AddScoped<IEmpleadosParaAcceso, EmpleadosParaAcceso>();
        servicios.AddScoped<Entrar>();
        servicios.AddScoped<Salir>();
        servicios.AddScoped<CambiarMiContrasena>();
        servicios.AddScoped<RestablecerContrasena>();
        servicios.AddScoped<DarAcceso>();
    }

    public static void MapAuth(this WebApplication app)
    {
        var auth = app.MapRecurso("/api/v1/auth", "Autenticación");
        MapSesion(auth);
        MapContrasenas(auth);
        MapAcceso(app.MapRecurso("/api/v1/empleados", "Empleados"));
    }

    private static void MapSesion(RouteGroupBuilder auth)
    {
        auth.MapPost("/login", async (
                HttpRequest peticion, Entrar entrar, Auditar auditar, CancellationToken cancelacion) =>
            {
                var (email, contrasena) = await AuthEntrada.LeerLogin(peticion, cancelacion);
                try
                {
                    var sesion = await entrar.Ejecutar(email, contrasena, cancelacion);
                    await auditar.RegistrarAcceso(Accion.AccesoEntrar, sesion.IdUsuario);
                    return sesion;
                }
                catch (CredencialesInvalidasException)
                {
                    await auditar.RegistrarAcceso(Accion.AccesoFallido, idAutor: null, email);
                    throw;
                }
            })
            .AllowAnonymous()
            .WithSummary("Iniciar sesión")
            .WithDescription(
                "El token dura 8 horas. Tras 5 intentos fallidos, el correo se bloquea 15 minutos. Con "
                + "`debe_cambiar_password`, la contraseña la definió RH: pide cambiarla con `PUT /auth/me/password`.")
            .DocumentaCuerpo<LoginRequest>()
            .ProducesErrores(429);

        auth.MapGet("/me", (ClaimsPrincipal usuario) => new UsuarioActualResponse(usuario.IdUsuario()))
            .WithSummary("Quién inició la sesión");

        // Pública para que también se pueda salir con una sesión vencida.
        auth.MapPost("/logout", async (HttpRequest peticion, Salir salir, CancellationToken cancelacion) =>
            {
                if (peticion.Token() is not { } token)
                {
                    return Results.Challenge();
                }

                await salir.Ejecutar(token, cancelacion);
                return Results.NoContent();
            })
            .AllowAnonymous()
            .WithSummary("Cerrar la sesión")
            .Produces(204);
    }

    private static void MapContrasenas(RouteGroupBuilder auth)
    {
        auth.MapPut("/me/password", async (
                HttpRequest peticion,
                ClaimsPrincipal usuario,
                CambiarMiContrasena cambiar,
                Auditar auditar,
                CancellationToken cancelacion) =>
            {
                var (actual, nueva) = await AuthEntrada.LeerCambio(peticion, cancelacion);
                var id = usuario.IdUsuario();
                await cambiar.Ejecutar(id, peticion.Token()!, actual, nueva, cancelacion);
                await auditar.Registrar(Accion.PasswordCambiar, id);
                return Results.NoContent();
            })
            .WithSummary("Cambiar mi contraseña")
            .WithDescription("Cierra mis demás sesiones. Responde 403 si la contraseña actual no es correcta.")
            .DocumentaCuerpo<CambiarPasswordRequest>()
            .Produces(204)
            .ProducesErrores(403);

        auth.MapPut("/usuarios/{id_usuario}/password", async (
                string id_usuario,
                HttpRequest peticion,
                RestablecerContrasena restablecer,
                Auditar auditar,
                CancellationToken cancelacion) =>
            {
                var id = Entrada.IdDeRuta("id_usuario", id_usuario);
                var contrasena = await AuthEntrada.LeerContrasena(peticion, cancelacion);
                await restablecer.Ejecutar(id, contrasena, cancelacion);
                await auditar.Registrar(Accion.PasswordRestablecer, id);
                return Results.NoContent();
            })
            .RequierePermiso(Permiso.AccesosAdministrar)
            .WithSummary("Restablecer la contraseña de una cuenta (solo RH)")
            .WithDescription("Cierra todas sus sesiones y quita el bloqueo por intentos fallidos.")
            .DocumentaCuerpo<RestablecerPasswordRequest>()
            .Produces(204)
            .ProducesErrores(403, 404);
    }

    private static void MapAcceso(RouteGroupBuilder empleados) =>
        empleados.MapPost("/{id_empleado}/acceso", async (
                string id_empleado,
                HttpRequest peticion,
                DarAcceso darAcceso,
                Auditar auditar,
                CancellationToken cancelacion) =>
            {
                var id = Entrada.IdDeRuta("id_empleado", id_empleado);
                var (contrasena, email) = await AuthEntrada.LeerAcceso(peticion, cancelacion);
                var acceso = await darAcceso.Ejecutar(id, email, contrasena, cancelacion);
                await auditar.Registrar(Accion.CuentaCrear, acceso.IdUsuario);
                return Results.Json(acceso, statusCode: 201);
            })
            .RequierePermiso(Permiso.AccesosAdministrar)
            .WithSummary("Dar acceso a un empleado (solo RH)")
            .WithDescription("Crea su cuenta con la contraseña. Sin `email`, usa su correo empresarial.")
            .DocumentaCuerpo<OtorgarAccesoRequest>()
            .Produces<AccesoDto>(201)
            .ProducesErrores(403, 404, 409);
}
