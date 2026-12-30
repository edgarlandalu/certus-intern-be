using Certus.Api.Modules.Auditoria.Application;
using Certus.Api.Modules.Auditoria.Domain;
using Certus.Api.Modules.Auth.Application;
using Certus.Api.Modules.Auth.Domain;
using Certus.Api.Modules.Auth.Presentation;
using Certus.Api.Modules.Empleados.Application;
using Certus.Api.Modules.Empleados.Domain;
using Certus.Api.Modules.Roles.Application;
using Certus.Api.Modules.Roles.Domain;
using Certus.Api.Modules.Roles.Infrastructure;
using Certus.Api.Shared;
using Microsoft.EntityFrameworkCore;

namespace Certus.Api.Comandos;

public sealed record DatosPrimerRh(string Correo, string Nombre, string Paterno, string Contrasena);

/// <summary>Para una base nueva: las demás personas se dan de alta desde la API.</summary>
public sealed class CrearPrimerRh(
    CertusDbContext db,
    IPersonasDeRh personasDeRh,
    AdministrarEmpleados empleados,
    AdministrarRolDeEmpleado roles,
    DarAcceso darAcceso,
    RegistrarAccion registrarAccion,
    ITransacciones transacciones)
{
    private const int MaximoNombre = 50;

    public async Task<string> Ejecutar(DatosPrimerRh datos, CancellationToken cancelacion)
    {
        ExigirValidos(datos);
        await transacciones.Ejecutar(() => Crear(datos, cancelacion), cancelacion);
        return "Listo: ya puede entrar y dar de alta a los demás";
    }

    private static void ExigirValidos(DatosPrimerRh datos)
    {
        if (datos.Contrasena.EnumerateRunes().Count() is < AuthEntrada.MinimoContrasena or > Entrada.MaximoContrasena)
        {
            throw new ComandoFallidoException(
                $"La contraseña debe tener de {AuthEntrada.MinimoContrasena} a {Entrada.MaximoContrasena} caracteres");
        }

        if (datos.Nombre.Length is 0 or > MaximoNombre || datos.Paterno.Length is 0 or > MaximoNombre)
        {
            throw new ComandoFallidoException($"El nombre y el apellido deben tener de 1 a {MaximoNombre} caracteres");
        }
    }

    private async Task Crear(DatosPrimerRh datos, CancellationToken cancelacion)
    {
        var idRol = await db.Set<RolCatalogoModel>()
            .Where(rol => rol.RolBase == NombreRol.RH)
            .Select(rol => (Guid?)rol.Id)
            .FirstOrDefaultAsync(cancelacion)
            ?? throw new ComandoFallidoException("Falta el rol RH: ejecuta antes el comando migrar");
        if ((await personasDeRh.ConAccesoBloqueadas(cancelacion)).Count > 0)
        {
            throw new ComandoFallidoException(
                "Ya hay una persona de RH con acceso: da de alta a las demás desde la API");
        }

        var correo = CorreoDeAcceso.Normalizar(datos.Correo);

        // Todavía no existe nadie de RH que pueda hacerlo.
        var sistema = new AlcanceEmpleados(EsRh: true, Guid.NewGuid(), new HashSet<Guid>());
        var empleado = await empleados.Crear(
            new CambiosEmpleado
            {
                Nombre = new(datos.Nombre),
                Paterno = new(datos.Paterno),
                Estatus = new(Empleado.Activo),
                CorreoEmpresarial = new(correo),
            },
            sistema,
            cancelacion);
        await roles.Asignar(empleado.Id, idRol, cancelacion);
        var acceso = await darAcceso.Ejecutar(empleado.Id, correo, datos.Contrasena, cancelacion);
        await registrarAccion.Ejecutar(
            Accion.CuentaCrear, acceso.IdUsuario.ToString(), campos: [], idAutor: null, ip: null, cancelacion);
    }
}
