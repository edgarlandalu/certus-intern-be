using Certus.Api.Modules.Auth.Domain;
using Certus.Api.Modules.Empleados.Domain;
using Certus.Api.Modules.Organizacion.Domain;
using Certus.Api.Modules.Roles.Infrastructure;
using Certus.Api.Modules.Usuarios.Infrastructure;
using Certus.Api.Modules.Vacaciones.Application;
using Certus.Api.Modules.Vacaciones.Domain;
using Certus.Api.Shared;
using Microsoft.EntityFrameworkCore;

namespace Certus.Api.Comandos;

/// <summary>
/// Cuentas ficticias con un proceso de vacaciones en cada etapa. Las solicitudes pasan por los casos de uso, así que
/// cumplen las reglas de la API. No modifica lo que ya exista.
/// </summary>
public sealed class SembrarPrueba(
    CertusDbContext db,
    IUsuarios usuarios,
    AjustarSaldo ajustarSaldo,
    Solicitar solicitar,
    ResolverSolicitud resolver,
    CancelarSolicitud cancelar,
    ITransacciones transacciones,
    TimeProvider reloj)
{
    private const string Clave = "Prueba1234";
    private const string Soporte = "Prueba · Soporte";
    private const string Desarrollo = "Prueba · Desarrollo";
    private const string Rh = "Prueba · RH";
    private const string Direccion = "Prueba · Dirección";

    private static readonly Persona[] Personas =
    [
        new("direccion", "Elena", "Vega", "Directora General", Direccion, RolBase.GERENCIA_GENERAL, 10),
        new("gerente.it", "Luis", "Mora", "Gerente IT", Soporte, RolBase.GERENTE, 6, Soporte, Desarrollo),
        new("coord.soporte", "Carla", "Ríos", "Coordinador de Soporte", Soporte, RolBase.COORDINADOR, 4, Soporte),
        new("coord.desarrollo", "Diego", "Luna", "Coordinador de Desarrollo", Desarrollo, RolBase.COORDINADOR, 4, Desarrollo),
        new("soporte", "Ana", "Pérez", "Analista de Soporte", Soporte, RolBase.EMPLEADO, 3),
        new("desarrollo", "Beto", "Díaz", "Desarrollador", Desarrollo, RolBase.EMPLEADO, 2),
        new("gerente.rh", "Rosa", "Gil", "Gerente de RH", Rh, RolBase.RH, 7, Rh),
        new("rh", "Hugo", "Paz", "Analista de RH", Rh, RolBase.RH, 2),
    ];

    /// <param name="permitido">Crea cuentas con una contraseña conocida: nunca en producción.</param>
    public async Task<string> Ejecutar(bool permitido, CancellationToken cancelacion)
    {
        if (!permitido)
        {
            throw new ComandoFallidoException(
                "Este comando crea cuentas con contraseña conocida: exige PERMITIR_DATOS_PRUEBA=1 y nunca se usa en "
                + "producción");
        }

        await transacciones.Ejecutar(
            async () =>
            {
                var porClave = await CrearPersonas(cancelacion);
                await DescontarAniosAnteriores(porClave, cancelacion);
                await CrearSolicitudes(porClave, cancelacion);
            },
            cancelacion);
        return string.Join(
            '\n',
            Personas.Select(p => $"{p.Correo,-36} {p.Rol,-17} {p.Puesto}")
                .Prepend($"Datos de prueba creados. Contraseña de todas: {Clave}"));
    }

    private async Task<Dictionary<string, UsuarioActual>> CrearPersonas(CancellationToken cancelacion)
    {
        var correos = Personas.Select(persona => persona.Correo).ToArray();
        if (await db.Set<UsuarioModel>().AnyAsync(usuario => correos.Contains(usuario.Email), cancelacion))
        {
            throw new ComandoFallidoException("Los datos de prueba ya existen en esta base; no se cambió nada");
        }

        var roles = await db.Set<RolCatalogoModel>().ToDictionaryAsync(rol => rol.Nombre, rol => rol.Id, cancelacion);
        if (!roles.ContainsKey(nameof(RolBase.GERENCIA_GENERAL)))
        {
            throw new ComandoFallidoException("Faltan los roles: ejecuta antes el comando migrar");
        }

        var departamentos = new[] { Soporte, Desarrollo, Rh, Direccion }
            .ToDictionary(nombre => nombre, nombre => new Departamento(Guid.NewGuid(), nombre, Descripcion: null));
        db.AddRange(departamentos.Values);
        var hash = Contrasena.Cifrar(Clave);
        var idsUsuario = new Dictionary<string, Guid>();
        foreach (var (indice, persona) in Personas.Index())
        {
            var puesto = new Puesto(Guid.NewGuid(), $"Prueba · {persona.Puesto}", Nivel: 1, Descripcion: null);
            var empleado = new Empleado
            {
                Id = Guid.NewGuid(),
                Codigo = $"PRUEBA{indice + 1:00}",
                Nombre = persona.Nombre,
                Paterno = persona.Paterno,
                Estatus = Empleado.Activo,
                Alta = AMedianoche(Alta(persona)),
                CorreoEmpresarial = persona.Correo,
                IdDepartamento = departamentos[persona.Departamento].Id,
                IdPuesto = puesto.Id,
            };
            var usuario = new UsuarioModel
            {
                Id = Guid.NewGuid(),
                Email = persona.Correo,
                Estatus = Empleado.Activo,
                IdEmpleado = empleado.Id,
                PasswordHash = hash,
            };
            idsUsuario[persona.Clave] = usuario.Id;
            db.AddRange(puesto, empleado, usuario);
            db.Add(new RolEmpleadoModel { IdEmpleado = empleado.Id, IdRol = roles[persona.Rol.ToString()] });
            db.AddRange(persona.ACargo.Select(departamento => new Jefatura(
                Guid.NewGuid(),
                departamentos[departamento].Id,
                puesto.Id,
                IdDepartamentoResponde: null,
                empleado.Id,
                AMedianoche(reloj.Hoy()))));
        }

        await db.SaveChangesAsync(cancelacion);

        var porClave = new Dictionary<string, UsuarioActual>();
        foreach (var (clave, id) in idsUsuario)
        {
            porClave[clave] = await usuarios.Buscar(id, cancelacion);
        }

        return porClave;
    }

    /// <summary>Solo el último año cumplido conserva sus días.</summary>
    private async Task DescontarAniosAnteriores(
        Dictionary<string, UsuarioActual> porClave, CancellationToken cancelacion)
    {
        foreach (var persona in Personas)
        {
            var quienAjusta = porClave[persona.Clave == "rh" ? "gerente.rh" : "rh"];
            for (var anio = 1; anio < persona.Anios; anio++)
            {
                var ajuste = new Ajuste(
                    porClave[persona.Clave].IdEmpleado, anio, -Saldo.DiasPorAnio(anio), "Días tomados antes del sistema");
                await ajustarSaldo.Ejecutar(quienAjusta, ajuste, cancelacion);
            }
        }
    }

    private async Task CrearSolicitudes(Dictionary<string, UsuarioActual> porClave, CancellationToken cancelacion)
    {
        // Terminadas.
        var cancelada = await Pedir("soporte", 2, "Cancelada por quien la solicitó");
        await cancelar.Ejecutar(porClave["soporte"], cancelada, cancelacion);
        var rechazada = await Pedir("desarrollo", 2, "Rechazada por su coordinador");
        await resolver.Rechazar(porClave["coord.desarrollo"], rechazada, "Entrega de proyecto", cancelacion);
        var devuelta = await Pedir("desarrollo", 4, "Aprobada y después cancelada por RH");
        await Aprobar(devuelta, "coord.desarrollo", "rh");
        await cancelar.Ejecutar(porClave["rh"], devuelta, cancelacion);
        await Aprobar(await Pedir("desarrollo", 6, "Aprobada por completo"), "coord.desarrollo", "rh");

        // Una en espera en cada paso de cada ruta.
        await Pedir("soporte", 3, "Espera a la coordinadora de Soporte");
        await Aprobar(await Pedir("soporte", 8, "Con visto bueno; espera a RH"), "coord.soporte");
        await Pedir("coord.soporte", 5, "Espera a Gerente IT");
        await Aprobar(await Pedir("coord.desarrollo", 7, "Con visto bueno; espera a RH"), "gerente.it");
        await Pedir("gerente.it", 9, "Espera a Gerencia General");
        await Pedir("rh", 5, "Espera a la gerente de RH");
        await Pedir("gerente.rh", 10, "Espera a Gerencia General");
        await Pedir("direccion", 11, "Espera a RH");

        // Una semana completa, de lunes a sábado, esas semanas después del próximo lunes.
        async Task<Guid> Pedir(string clave, int semanas, string comentario)
        {
            var hoy = reloj.Hoy();
            var diasAlLunes = (((int)DayOfWeek.Monday - (int)hoy.DayOfWeek + 6) % 7) + 1;
            var lunes = hoy.AddDays(diasAlLunes + (7 * semanas));
            var datos = new NuevaSolicitud(new PeriodoSolicitado(lunes, lunes.AddDays(5)), comentario, IdMotivo: null);
            return (await solicitar.Ejecutar(porClave[clave], datos, cancelacion)).Id;
        }

        async Task Aprobar(Guid idSolicitud, params string[] claves)
        {
            foreach (var clave in claves)
            {
                await resolver.Aprobar(porClave[clave], idSolicitud, cancelacion);
            }
        }
    }

    /// <summary>30 días después del aniversario, para que haya cumplido justo esos años.</summary>
    private DateOnly Alta(Persona persona) => reloj.Hoy().AddYears(-persona.Anios).AddDays(-30);

    private static DateTimeOffset AMedianoche(DateOnly fecha) => new(fecha, TimeOnly.MinValue, TimeSpan.Zero);

    private sealed record Persona(
        string Clave,
        string Nombre,
        string Paterno,
        string Puesto,
        string Departamento,
        RolBase Rol,
        int Anios,
        params string[] ACargo)
    {
        public string Correo => $"{Clave}@prueba.certus.mx";
    }
}
