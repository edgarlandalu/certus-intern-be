using Certus.Api.Modules.Auth.Domain;

namespace Certus.Api.Comandos;

/// <summary>El mensaje se muestra a quien ejecuta el comando.</summary>
public sealed class ComandoFallidoException(string mensaje) : Exception(mensaje);

/// <summary>Tareas de administración, en la misma imagen que la API: <c>dotnet Certus.Api.dll migrar</c>.</summary>
public static class Comandos
{
    public static void AddComandos(this IServiceCollection servicios)
    {
        servicios.AddScoped<Migrar>();
        servicios.AddScoped<CrearPrimerRh>();
        servicios.AddScoped<SembrarPrueba>();
    }

    /// <returns>El código de salida, o null si no se pidió un comando y hay que servir la API.</returns>
    public static async Task<int?> EjecutarComando(this WebApplication app, string[] args)
    {
        // Lo que empieza con «-» es configuración de ASP.NET Core.
        if (args is not [var nombre, ..] || nombre.StartsWith('-'))
        {
            return null;
        }

        await using var alcance = app.Services.CreateAsyncScope();
        var servicios = alcance.ServiceProvider;
        try
        {
            var resultado = nombre switch
            {
                "migrar" => await servicios.GetRequiredService<Migrar>().Ejecutar(CancellationToken.None),
                "crear-primer-rh" => await servicios.GetRequiredService<CrearPrimerRh>()
                    .Ejecutar(PedirPrimerRh(), CancellationToken.None),
                "sembrar-prueba" => await servicios.GetRequiredService<SembrarPrueba>().Ejecutar(
                    app.Configuration["PERMITIR_DATOS_PRUEBA"] == "1", CancellationToken.None),
                _ => throw new ComandoFallidoException(
                    $"No existe el comando {nombre}. Usa migrar, crear-primer-rh o sembrar-prueba"),
            };
            Console.WriteLine(resultado);
            return 0;
        }
        catch (Exception error) when (
            error is ComandoFallidoException or CorreoInvalidoException or CuentaExistenteException)
        {
            await Console.Error.WriteLineAsync(error.Message);
            return 1;
        }
    }

    private static DatosPrimerRh PedirPrimerRh()
    {
        var datos = new DatosPrimerRh(
            Pedir("Correo"), Pedir("Nombre"), Pedir("Apellido paterno"), PedirContrasena("Contraseña (no se muestra)"));
        return PedirContrasena("Repite la contraseña") == datos.Contrasena
            ? datos
            : throw new ComandoFallidoException("Las contraseñas no coinciden");
    }

    private static string Pedir(string dato)
    {
        Console.Write($"{dato}: ");
        return Console.ReadLine()?.Trim() ?? "";
    }

    private static string PedirContrasena(string dato)
    {
        if (Console.IsInputRedirected)
        {
            return Console.ReadLine() ?? "";
        }

        Console.Write($"{dato}: ");
        var escrita = "";
        while (Console.ReadKey(intercept: true) is { Key: not ConsoleKey.Enter } tecla)
        {
            if (tecla.Key is ConsoleKey.Backspace)
            {
                escrita = escrita.Length > 0 ? escrita[..^1] : escrita;
            }
            else if (!char.IsControl(tecla.KeyChar))
            {
                escrita += tecla.KeyChar;
            }
        }

        Console.WriteLine();
        return escrita;
    }
}
