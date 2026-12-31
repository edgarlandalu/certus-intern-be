using System.Net.Http.Json;
using System.Text.Json;
using Certus.Api.Shared;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Certus.Tests;

/// <summary>Las pruebas que necesitan SQL Server crean una base propia y la borran al terminar.</summary>
public abstract class ConBasePropia : IAsyncDisposable
{
    protected static readonly string? Servidor = Environment.GetEnvironmentVariable("PRUEBAS_SQL");

    private readonly WebApplicationFactory<Program> _api = new WebApplicationFactory<Program>()
        .WithWebHostBuilder(host => host
            .UseSetting("ConnectionStrings:Certus", $"{Servidor ?? "Server=x"};Database=certus_prueba_{Guid.NewGuid():N}")
            .UseSetting("CORS_ORIGINS", "http://frontend.test"));

    protected static CancellationToken Cancelacion => TestContext.Current.CancellationToken;

    protected IServiceProvider Servicios => _api.Services;

    public async ValueTask DisposeAsync()
    {
        if (Servidor is not null)
        {
            await EnBase(db => db.Database.EnsureDeletedAsync(Cancelacion));
        }

        await _api.DisposeAsync();
        GC.SuppressFinalize(this);
    }

    protected async Task<string> Ejecutar<TComando>(Func<TComando, Task<string>> ejecutar)
        where TComando : notnull
    {
        await using var alcance = _api.Services.CreateAsyncScope();
        return await ejecutar(alcance.ServiceProvider.GetRequiredService<TComando>());
    }

    protected async Task EnBase(Func<CertusDbContext, Task> accion)
    {
        await using var alcance = _api.Services.CreateAsyncScope();
        await accion(alcance.ServiceProvider.GetRequiredService<CertusDbContext>());
    }

    protected async Task<HttpClient> Entrar(string email, string password)
    {
        var cliente = _api.CreateClient();
        cliente.BaseAddress = new Uri(cliente.BaseAddress!, "/api/v1/");
        var sesion = await cliente.PostAsJsonAsync("auth/login", new { email, password }, Cancelacion);
        var token = (await sesion.Content.ReadFromJsonAsync<JsonElement>(Cancelacion)).GetProperty("token").GetString();
        cliente.DefaultRequestHeaders.Authorization = new("Bearer", token);
        return cliente;
    }
}
