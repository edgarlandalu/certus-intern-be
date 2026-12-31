using System.Net.Http.Json;
using System.Text.Json;
using Certus.Api.Comandos;
using Certus.Api.Modules.Auditoria.Domain;
using Certus.Api.Modules.Auth.Domain;
using Certus.Api.Modules.Empleados.Domain;
using Certus.Api.Shared;
using Certus.Tests.Contrato;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Certus.Tests;

/// <summary>Las que necesitan SQL Server crean una base propia y la borran al terminar.</summary>
public sealed class ComandosTests : IAsyncDisposable
{
    private static readonly string? Servidor = Environment.GetEnvironmentVariable("PRUEBAS_SQL");
    private static readonly DatosPrimerRh Rosa = new(" Rosa@Certus.mx ", "Rosa", "Gil", "inicial123");

    private readonly WebApplicationFactory<Program> _api = new WebApplicationFactory<Program>()
        .WithWebHostBuilder(host => host
            .UseSetting("ConnectionStrings:Certus", $"{Servidor ?? "Server=x"};Database=certus_prueba_{Guid.NewGuid():N}")
            .UseSetting("CORS_ORIGINS", "http://frontend.test"));

    public async ValueTask DisposeAsync()
    {
        if (Servidor is not null)
        {
            await EnBase(db => db.Database.EnsureDeletedAsync(Cancelacion));
        }

        await _api.DisposeAsync();
    }

    /// <summary>Si falla, genera la migración que falta con <c>dotnet ef migrations add</c>.</summary>
    [Fact]
    public void Las_migraciones_incluyen_todo_el_modelo()
    {
        using var alcance = _api.Services.CreateScope();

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

    private static CancellationToken Cancelacion => TestContext.Current.CancellationToken;

    private async Task<string> Ejecutar<TComando>(Func<TComando, Task<string>> ejecutar)
        where TComando : notnull
    {
        await using var alcance = _api.Services.CreateAsyncScope();
        return await ejecutar(alcance.ServiceProvider.GetRequiredService<TComando>());
    }

    private async Task EnBase(Func<CertusDbContext, Task> accion)
    {
        await using var alcance = _api.Services.CreateAsyncScope();
        await accion(alcance.ServiceProvider.GetRequiredService<CertusDbContext>());
    }

    private async Task<string?> RolAlEntrar(string email, string password)
    {
        using var cliente = _api.CreateClient();
        var sesion = await cliente.PostAsJsonAsync("/api/v1/auth/login", new { email, password }, Cancelacion);
        var token = (await sesion.Content.ReadFromJsonAsync<JsonElement>(Cancelacion)).GetProperty("token").GetString();
        cliente.DefaultRequestHeaders.Authorization = new("Bearer", token);
        return (await cliente.GetFromJsonAsync<JsonElement>("/api/v1/roles/me", Cancelacion)).GetProperty("rol").GetString();
    }
}
