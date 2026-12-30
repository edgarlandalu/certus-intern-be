using Certus.Api.Modules.Usuarios.Domain;
using Certus.Api.Shared;

namespace Certus.Api.Modules.Usuarios.Presentation;

/// <summary>Documenta en Swagger el cuerpo de un PATCH.</summary>
public sealed record EditarUsuarioRequest(string Email);

public static class UsuariosEntrada
{
    public static async Task<string> LeerEmail(HttpRequest peticion, CancellationToken cancelacion)
    {
        var entrada = await Entrada.DelCuerpo(peticion, cancelacion);
        var email = entrada.Correo("email");
        entrada.ValidarCambios(noNulos: ["email"], opcionales: []);
        return email!;
    }

    public static (FiltroUsuarios Filtro, Pagina Pagina) LeerFiltro(
        string? limit, string? offset, string? buscar, string? idEmpleado)
    {
        var entrada = Entrada.DeParametros();
        var pagina = entrada.ParametrosDePagina(limit, offset);
        var filtro = new FiltroUsuarios(
            entrada.ParametroBuscar(buscar), entrada.ParametroIdOpcional("id_empleado", idEmpleado));
        entrada.Validar();
        return (filtro, pagina);
    }
}
