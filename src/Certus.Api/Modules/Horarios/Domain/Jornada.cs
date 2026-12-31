namespace Certus.Api.Modules.Horarios.Domain;

public enum TipoJornada
{
    DIURNA,
    MIXTA,
    NOCTURNA,
}

/// <summary>Horas de trabajo planeadas de un día. Si la salida es menor que la entrada, termina al día siguiente.</summary>
public sealed record Jornada
{
    private const int MinutosPorDia = 24 * 60;
    private const int MinimoDescanso = 30; // Art. 63 de la LFT.
    private const int MaximoTrabajado = 12 * 60; // Art. 68: ordinaria y extraordinaria juntas.
    private const int MinimoParaNocturna = 210; // Art. 60: con 3.5 horas de noche, la mixta se reputa nocturna.

    // De 20:00 a 6:00, en minutos desde el inicio del día de entrada. Un turno que llega a la noche siguiente ya es
    // nocturno por la primera.
    private static readonly (int Inicio, int Fin)[] Noches = [(0, 6 * 60), (20 * 60, 30 * 60)];

    /// <param name="descansoCuenta">La persona no puede salir en su descanso, así que es tiempo trabajado (art. 64).</param>
    public Jornada(TimeOnly entrada, TimeOnly salida, int minutosDescanso, bool descansoCuenta)
    {
        (Entrada, Salida, MinutosDescanso, DescansoCuenta) = (entrada, salida, minutosDescanso, descansoCuenta);
        if (entrada == salida)
        {
            throw new HorarioInvalidoException("La entrada y la salida no pueden ser iguales");
        }

        if (minutosDescanso < MinimoDescanso)
        {
            throw new HorarioInvalidoException($"El descanso debe ser de al menos {MinimoDescanso} minutos");
        }

        if (minutosDescanso >= Fin - Inicio)
        {
            throw new HorarioInvalidoException("El descanso no puede ocupar toda la jornada");
        }

        if (MinutosTrabajados > MaximoTrabajado)
        {
            throw new HorarioInvalidoException($"Una jornada no puede pasar de {MaximoTrabajado / 60} horas");
        }
    }

    public TimeOnly Entrada { get; }
    public TimeOnly Salida { get; }
    public int MinutosDescanso { get; }
    public bool DescansoCuenta { get; }

    public bool TerminaAlDiaSiguiente => Salida < Entrada;

    public int MinutosTrabajados => Fin - Inicio - (DescansoCuenta ? 0 : MinutosDescanso);

    // shortcut: no se sabe a qué hora es el descanso, así que uno nocturno también cuenta como noche; pedir su hora si
    // algún horario queda mal clasificado por eso.
    public TipoJornada Tipo => Noches.Sum(noche => Math.Max(Math.Min(Fin, noche.Fin) - Math.Max(Inicio, noche.Inicio), 0))
        switch
        {
            0 => TipoJornada.DIURNA,
            < MinimoParaNocturna => TipoJornada.MIXTA,
            _ => TipoJornada.NOCTURNA,
        };

    private int Inicio => Minutos(Entrada);

    private int Fin => Minutos(Salida) + (TerminaAlDiaSiguiente ? MinutosPorDia : 0);

    private static int Minutos(TimeOnly hora) => (hora.Hour * 60) + hora.Minute;
}
