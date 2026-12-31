using Certus.Api.Modules.Horarios.Domain;

namespace Certus.Api.Modules.Horarios.Application;

/// <summary>Decide a quién puede cambiarle el horario un usuario.</summary>
public sealed class PersonasACargo(IPersonal personal)
{
    /// <returns>Quien hace el cambio y las personas pedidas.</returns>
    /// <exception cref="HorarioPropioException">Una de ellas es él mismo.</exception>
    /// <exception cref="PersonaNoEncontradaException">Una no existe o está fuera de su alcance.</exception>
    public async Task<(Guid IdAutor, IReadOnlyDictionary<Guid, Persona> Personas)> Exigir(
        Guid idUsuario, IReadOnlyCollection<Guid> idsEmpleado, CancellationToken cancelacion)
    {
        var usuario = await personal.Usuario(idUsuario, cancelacion);
        if (idsEmpleado.Contains(usuario.IdEmpleado))
        {
            throw new HorarioPropioException();
        }

        var personas = await personal.Buscar(idsEmpleado, cancelacion);
        foreach (var id in idsEmpleado)
        {
            // Fuera del alcance responde lo mismo que si no existiera, para no revelarlo.
            if (!personas.TryGetValue(id, out var persona) || !usuario.Alcanza(persona))
            {
                throw new PersonaNoEncontradaException(id);
            }
        }

        return (usuario.IdEmpleado, personas);
    }
}

/// <summary>Reúne por qué no se puede cambiar el horario de cada persona, para informarlas juntas.</summary>
public sealed class Rechazos
{
    private readonly List<string> _motivos = [];
    private bool _encimada;

    public void Intentar(string nombre, Action accion)
    {
        try
        {
            accion();
        }
        catch (Exception error) when (error is HorarioInvalidoException or AsignacionEncimadaException)
        {
            _motivos.Add($"{nombre}: {error.Message}");
            _encimada |= error is AsignacionEncimadaException;
        }
    }

    /// <exception cref="AsignacionEncimadaException">Alguna se encima con otra.</exception>
    /// <exception cref="HorarioInvalidoException">Las demás.</exception>
    public void Lanzar()
    {
        if (_motivos.Count > 0)
        {
            var mensaje = string.Join("; ", _motivos);
            throw _encimada ? new AsignacionEncimadaException(mensaje) : new HorarioInvalidoException(mensaje);
        }
    }
}
