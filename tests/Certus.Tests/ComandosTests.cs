using System.Net.Http.Json;
using System.Text.Json;
using Certus.Api.Comandos;
using Certus.Api.Modules.Auditoria.Domain;
using Certus.Api.Modules.Auth.Domain;
using Certus.Api.Modules.Empleados.Domain;
using Certus.Api.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Certus.Tests;

public sealed class ComandosTests : ConBasePropia
{
    private static readonly DatosPrimerRh Rosa = new(" Rosa@Certus.mx ", "Rosa", "Gil", "inicial123");

    /// <summary>Si falla, genera la migración que falta con <c>dotnet ef migrations add</c>.</summary>
    [Fact]
    public void Las_migraciones_incluyen_todo_el_modelo()
    {
        using var alcance = Servicios.CreateScope();

        Assert.False(alcance.ServiceProvider.GetRequiredService<CertusDbContext>().Database.HasPendingModelChanges());
    }

    [Fact]
    public async Task Crea_a_la_primera_persona_de_RH_una_sola_vez()
    {
        Assert.SkipWhen(Servidor is null, "Necesita PRUEBAS_SQL");
        await Ejecutar<Migrar>(comando => comando.Ejecutar(Cancelacion));
        await Ejecutar<Migrar>(comando => comando.Ejecutar(Cancelacion)); // Repetirlo no cambia nada.

        await Assert.ThrowsAsync<ComandoFallidoException>(() => Crear(Rosa with { Contrasena = "corta" }));
        await Assert.ThrowsAsync<ComandoFallidoException>(() => Crear(Rosa with { Nombre = "" }));
        await Assert.ThrowsAsync<CorreoInvalidoException>(() => Crear(Rosa with { Correo = "rosa" }));
        await EnBase(async db => Assert.False(await db.Set<Empleado>().AnyAsync(Cancelacion)));

        // Dos a la vez: solo una lo consigue.
        var intentos = new[] { Crear(Rosa), Crear(Rosa with { Correo = "otra@certus.mx" }) };
        await Task.WhenAll(intentos).ContinueWith(_ => { }, TaskScheduler.Default);
        Assert.IsType<ComandoFallidoException>(
            Assert.Single(intentos, intento => intento.IsFaulted).Exception!.InnerException);
        await EnBase(async db =>
        {
            var empleado = Assert.Single(await db.Set<Empleado>().ToListAsync(Cancelacion));
            var rastro = Assert.Single(await db.Set<RegistroAuditoria>().ToListAsync(Cancelacion));
            Assert.Equal((Accion.CuentaCrear, (Guid?)null), (rastro.Accion, rastro.IdAutor));
            Assert.Equal("RH", await RolAlEntrar(empleado.CorreoEmpresarial!, Rosa.Contrasena));
        });

        Task<string> Crear(DatosPrimerRh datos) => Ejecutar<CrearPrimerRh>(comando => comando.Ejecutar(datos, Cancelacion));
    }

    [Fact]
    public async Task Los_datos_de_prueba_se_crean_solo_con_permiso_y_una_vez()
    {
        Assert.SkipWhen(Servidor is null, "Necesita PRUEBAS_SQL");
        await Ejecutar<Migrar>(comando => comando.Ejecutar(Cancelacion));

        await Assert.ThrowsAsync<ComandoFallidoException>(() => Sembrar(permitido: false));
        await Sembrar(permitido: true);
        await Assert.ThrowsAsync<ComandoFallidoException>(() => Sembrar(permitido: true));

        await EnBase(async db => Assert.Equal(8, await db.Set<Empleado>().CountAsync(Cancelacion)));
        Assert.Equal("GERENCIA_GENERAL", await RolAlEntrar("direccion@prueba.certus.mx", "Prueba1234"));

        Task<string> Sembrar(bool permitido) =>
            Ejecutar<SembrarPrueba>(comando => comando.Ejecutar(permitido, Cancelacion));
    }

    private async Task<string?> RolAlEntrar(string email, string password)
    {
        using var cliente = await Entrar(email, password);
        return (await cliente.GetFromJsonAsync<JsonElement>("roles/me", Cancelacion)).GetProperty("rol").GetString();
    }
}
