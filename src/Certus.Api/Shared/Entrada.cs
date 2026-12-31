using System.Globalization;
using System.Text.Json;

namespace Certus.Api.Shared;

public sealed record ErrorDeEntrada(string Type, object[] Loc, string Msg);

public sealed class EntradaInvalidaException(IReadOnlyList<ErrorDeEntrada> errores) : Exception("Entrada inválida")
{
    public IReadOnlyList<ErrorDeEntrada> Errores { get; } = errores;
}

/// <summary>
/// Lee parámetros y cuerpos JSON, y reúne los errores de todos los campos con el formato y los mensajes de FastAPI.
/// Después de leer, <see cref="Validar"/> los lanza juntos.
/// </summary>
public sealed class Entrada
{
    public const int MaximoContrasena = 128;
    public const int MaximoBytesDelCuerpo = 1024 * 1024;

    private const string FormatoFecha = "yyyy-MM-dd";
    private const string FormatoHora = "HH:mm";
    private const string NoEsObjeto = "Input should be a valid dictionary or object to extract fields from";

    private static readonly string[] FormatosFechaHora =
        [FormatoFecha, "yyyy-MM-dd'T'HH:mmK", "yyyy-MM-dd'T'HH:mm:ssK", "yyyy-MM-dd'T'HH:mm:ss.FFFFFFFK"];

    private readonly List<ErrorDeEntrada> _errores;
    private readonly JsonElement _cuerpo;
    private readonly object[] _lugar;

    private Entrada(JsonElement cuerpo)
        : this(cuerpo, ["body"], [])
    {
    }

    private Entrada(JsonElement cuerpo, object[] lugar, List<ErrorDeEntrada> errores) =>
        (_cuerpo, _lugar, _errores) = (cuerpo, lugar, errores);

    public static Entrada DeParametros() => new(default);

    public static async Task<Entrada> DelCuerpo(HttpRequest peticion, CancellationToken cancelacion)
    {
        using var contenido = new MemoryStream();
        await peticion.Body.CopyToAsync(contenido, cancelacion);
        if (contenido.Length == 0)
        {
            throw Invalida("missing", ["body"], "Field required");
        }

        try
        {
            using var json = JsonDocument.Parse(contenido.ToArray());
            return json.RootElement.ValueKind == JsonValueKind.Object
                ? new Entrada(json.RootElement.Clone())
                : throw Invalida(
                    "model_attributes_type",
                    ["body"],
                    NoEsObjeto);
        }
        catch (JsonException error)
        {
            throw Invalida("json_invalid", ["body", error.BytePositionInLine ?? 0], "JSON decode error");
        }
    }

    public DateOnly ParametroFecha(string nombre, string? valor) =>
        valor is null
            ? Error<DateOnly>("missing", ["query", nombre], "Field required")
            : FechaValida(["query", nombre], valor);

    public DateOnly FechaDeRuta(string nombre, string valor) => FechaValida(["path", nombre], valor);

    private DateOnly FechaValida(object[] loc, string valor) =>
        LeerFecha(valor) ?? Error<DateOnly>("date_type", loc, "Input should be a valid date");

    public DateOnly? ParametroFechaOpcional(string nombre, string? valor) =>
        valor is null ? null : ParametroFecha(nombre, valor);

    public Guid ParametroId(string nombre, string valor) =>
        Guid.TryParse(valor, out var id)
            ? id
            : Error<Guid>("uuid_parsing", ["path", nombre], "Input should be a valid UUID");

    public Guid? ParametroIdOpcional(string nombre, string? valor) =>
        valor is null ? null
        : Guid.TryParse(valor, out var id) ? id
        : Error<Guid?>("uuid_parsing", ["query", nombre], "Input should be a valid UUID");

    public T? ParametroOpcion<T>(string nombre, string? valor) where T : struct, Enum =>
        valor is null ? null : LeerOpcion<T>(["query", nombre], valor);

    /// <summary>`limit`, sin el cual se devuelve todo, y `offset`.</summary>
    public Pagina ParametrosDePagina(string? limit, string? offset) => new(
        ParametroEntero(["query", "limit"], limit, minimo: 1, maximo: 100),
        ParametroEntero(["query", "offset"], offset, minimo: 0, maximo: 1_000_000) ?? 0);

    public string? ParametroBuscar(string? valor) => valor is null ? null : LargoMaximo(["query", "buscar"], valor, 100);

    public int EnteroDeRuta(string nombre, string valor, int minimo, int maximo) =>
        ParametroEntero(["path", nombre], valor, minimo, maximo) ?? 0;

    public int ParametroEntero(string nombre, string? valor, int minimo, int maximo) =>
        valor is null
            ? Error<int>("missing", ["query", nombre], "Field required")
            : ParametroEntero(["query", nombre], valor, minimo, maximo) ?? 0;

    private int? ParametroEntero(object[] loc, string? valor, int minimo, int maximo)
    {
        if (valor is null)
        {
            return null;
        }

        return double.TryParse(valor, NumberStyles.Integer, CultureInfo.InvariantCulture, out var numero)
            ? EnRango(loc, numero, minimo, maximo)
            : Error<int?>(
                "int_parsing", loc, "Input should be a valid integer, unable to parse string as an integer");
    }

    /// <summary>Lee el id de una ruta que no tiene más parámetros.</summary>
    public static Guid IdDeRuta(string nombre, string valor)
    {
        var entrada = DeParametros();
        var id = entrada.ParametroId(nombre, valor);
        entrada.Validar();
        return id;
    }

    public bool Tiene(string campo) => _cuerpo.TryGetProperty(campo, out _);

    /// <summary>Un campo no obligatorio devuelve null si no se envió o si se envió como null.</summary>
    public string? Texto(
        string campo, int maximo, int minimo = 0, bool obligatorio = false, bool recortar = true)
    {
        if (TextoEnviado(campo, obligatorio) is not { } texto)
        {
            return null;
        }

        texto = recortar ? texto.Trim() : texto;
        return texto.Length < minimo ? MuyCorto(campo, minimo) : LargoMaximo(Loc(campo), texto, maximo);
    }

    /// <summary>Se lee tal cual, con sus espacios, y cuenta caracteres completos: un emoji es uno, como en Python.</summary>
    public string? Contrasena(string campo, int minimo)
    {
        if (TextoEnviado(campo, obligatorio: true) is not { } texto)
        {
            return null;
        }

        var largo = texto.EnumerateRunes().Count();
        return largo < minimo ? MuyCorto(campo, minimo)
            : largo > MaximoContrasena ? MuyLargo(Loc(campo), MaximoContrasena)
            : texto;
    }

    public string? Correo(string campo, bool obligatorio = false)
    {
        if (TextoEnviado(campo, obligatorio) is not { } texto)
        {
            return null;
        }

        return Shared.Correo.Normalizar(texto)
            ?? Error<string>("value_error", Loc(campo), "value is not a valid email address");
    }

    public int? Entero(string campo, int minimo, int maximo, bool obligatorio = false)
    {
        if (!TieneValor(campo, obligatorio, out var valor))
        {
            return null;
        }

        object[] loc = Loc(campo);
        if (valor.ValueKind != JsonValueKind.Number)
        {
            return Error<int?>("int_type", loc, "Input should be a valid integer");
        }

        // Como double, un número enorme también se compara con el rango en lugar de fallar.
        return EnRango(loc, valor.GetDouble(), minimo, maximo);
    }

    private int? EnRango(object[] loc, double numero, int minimo, int maximo)
    {
        if (numero < minimo)
        {
            return Error<int?>("greater_than_equal", loc, $"Input should be greater than or equal to {minimo}");
        }

        if (numero > maximo)
        {
            return Error<int?>("less_than_equal", loc, $"Input should be less than or equal to {maximo}");
        }

        return double.IsInteger(numero)
            ? (int)numero
            : Error<int?>(
                "int_from_float", loc, "Input should be a valid integer, got a number with a fractional part");
    }

    /// <summary>Solo true o false de JSON.</summary>
    public bool? Booleano(string campo, bool obligatorio = false)
    {
        if (!TieneValor(campo, obligatorio, out var valor))
        {
            return null;
        }

        return valor.ValueKind is JsonValueKind.True or JsonValueKind.False
            ? valor.GetBoolean()
            : Error<bool?>("bool_type", Loc(campo), "Input should be a valid boolean");
    }

    /// <summary>Rechaza los campos que no existen, para quien los envía creyendo que se guardan.</summary>
    public void SoloCampos(params string[] conocidos)
    {
        foreach (var campo in _cuerpo.EnumerateObject().Select(campo => campo.Name).Except(conocidos))
        {
            Error<object>("extra_forbidden", Loc(campo), "Extra inputs are not permitted");
        }
    }

    public Guid? Id(string campo, bool obligatorio = false)
    {
        if (!TieneValor(campo, obligatorio, out var valor))
        {
            return null;
        }

        return LeerId(Loc(campo), valor);
    }

    private Guid? LeerId(object[] loc, JsonElement valor) =>
        Guid.TryParse(LeerTexto(valor), out var id)
            ? id
            : Error<Guid?>("uuid_parsing", loc, "Input should be a valid UUID");

    /// <param name="anteriorA">Si se indica, la fecha debe ser de un día anterior.</param>
    public DateOnly? Fecha(string campo, bool obligatorio = false, DateOnly? anteriorA = null)
    {
        if (!TieneValor(campo, obligatorio, out var valor))
        {
            return null;
        }

        if (LeerFecha(LeerTexto(valor)) is not { } fecha)
        {
            return Error<DateOnly?>("date_type", Loc(campo), "Input should be a valid date");
        }

        return fecha >= anteriorA
            ? Error<DateOnly?>("date_past", Loc(campo), "Date should be in the past")
            : fecha;
    }

    /// <summary>Fecha con hora en ISO 8601. Sin zona horaria se entiende UTC; sin hora, medianoche.</summary>
    public DateTimeOffset? FechaHora(string campo)
    {
        if (!TieneValor(campo, obligatorio: false, out var valor))
        {
            return null;
        }

        return DateTimeOffset.TryParseExact(
            LeerTexto(valor), FormatosFechaHora, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var fecha)
                ? fecha
                : Error<DateTimeOffset?>(
                    "datetime_from_date_parsing", Loc(campo), "Input should be a valid datetime or date");
    }

    /// <summary>Hora y minutos, de 00:00 a 23:59.</summary>
    public TimeOnly? Hora(string campo, bool obligatorio = false)
    {
        if (!TieneValor(campo, obligatorio, out var valor))
        {
            return null;
        }

        return TimeOnly.TryParseExact(
            LeerTexto(valor), FormatoHora, CultureInfo.InvariantCulture, DateTimeStyles.None, out var hora)
                ? hora
                : Error<TimeOnly?>("time_parsing", Loc(campo), "Input should be in a valid time format");
    }

    /// <summary>Lista obligatoria de objetos. Los errores de cada uno indican su posición.</summary>
    public IReadOnlyList<T>? Lista<T>(string campo, int minimo, int maximo, Func<Entrada, T> leer) where T : class
    {
        return Elementos(campo, minimo, maximo)?.Select(LeerElemento).OfType<T>().ToArray();

        T? LeerElemento(JsonElement elemento, int indice)
        {
            object[] lugar = [.. Loc(campo), indice];
            return elemento.ValueKind == JsonValueKind.Object
                ? leer(new Entrada(elemento, lugar, _errores))
                : Error<T>("model_attributes_type", lugar, NoEsObjeto);
        }
    }

    /// <summary>Lista obligatoria de ids; los repetidos cuentan una vez.</summary>
    public IReadOnlyList<Guid>? Ids(string campo, int minimo, int maximo) =>
        Elementos(campo, minimo, maximo)?
            .Select((elemento, indice) => LeerId([.. Loc(campo), indice], elemento))
            .OfType<Guid>()
            .Distinct()
            .ToArray();

    /// <returns>null si no es una lista con esa cantidad de elementos, que queda como error.</returns>
    private JsonElement[]? Elementos(string campo, int minimo, int maximo)
    {
        if (!TieneValor(campo, obligatorio: true, out var valor))
        {
            return null;
        }

        if (valor.ValueKind != JsonValueKind.Array)
        {
            return Error<JsonElement[]>("list_type", Loc(campo), "Input should be a valid list");
        }

        var cantidad = valor.GetArrayLength();
        if (cantidad < minimo)
        {
            return Error<JsonElement[]>(
                "too_short", Loc(campo), $"List should have at least {minimo} {NombreDeElementos(minimo)}, not {cantidad}");
        }

        return cantidad > maximo
            ? Error<JsonElement[]>(
                "too_long", Loc(campo), $"List should have at most {maximo} {NombreDeElementos(maximo)}, not {cantidad}")
            : [.. valor.EnumerateArray()];
    }

    public T? Opcion<T>(string campo, bool obligatorio = false) where T : struct, Enum
    {
        if (!TieneValor(campo, obligatorio, out var valor))
        {
            return null;
        }

        return LeerOpcion<T>(Loc(campo), LeerTexto(valor));
    }

    /// <summary>Lista de algunas de las opciones; las repetidas cuentan una vez.</summary>
    public IReadOnlySet<string>? Conjunto(string campo, IReadOnlyList<string> opciones, bool obligatorio = false)
    {
        if (!TieneValor(campo, obligatorio, out var valor))
        {
            return null;
        }

        if (valor.ValueKind != JsonValueKind.Array)
        {
            return Error<IReadOnlySet<string>>("set_type", Loc(campo), "Input should be a valid set");
        }

        return valor.EnumerateArray()
            .Select((elemento, indice) => UnaDe(opciones, [.. Loc(campo), indice], LeerTexto(elemento)))
            .OfType<string>()
            .ToHashSet();
    }

    /// <summary>El valor ya leído de un campo, o null si no se envió.</summary>
    public Campo<T>? Enviado<T>(string campo, T valor) => Tiene(campo) ? new Campo<T>(valor) : null;

    private T? LeerOpcion<T>(object[] loc, string? texto) where T : struct, Enum
    {
        // Compara nombres porque Enum.TryParse también acepta números.
        return UnaDe(Enum.GetNames<T>(), loc, texto) is { } nombre ? Enum.Parse<T>(nombre) : null;
    }

    private string? UnaDe(IReadOnlyList<string> opciones, object[] loc, string? texto)
    {
        if (texto is not null && opciones.Contains(texto))
        {
            return texto;
        }

        var citadas = opciones.Select(opcion => $"'{opcion}'").ToArray();
        return Error<string>("enum", loc, $"Input should be {string.Join(", ", citadas[..^1])} or {citadas[^1]}");
    }

    /// <summary>Un PATCH cambia al menos un campo y no vacía los obligatorios.</summary>
    public void ValidarCambios(string[] noNulos, string[] opcionales)
    {
        Validar();
        if (!noNulos.Concat(opcionales).Any(Tiene))
        {
            throw CuerpoInvalido("Debe proporcionar al menos un campo para actualizar");
        }

        if (noNulos.FirstOrDefault(EsNulo) is { } campo)
        {
            throw CuerpoInvalido($"El campo {campo} no puede ser nulo");
        }
    }

    /// <summary>Error de una regla que relaciona varios campos.</summary>
    public static EntradaInvalidaException CuerpoInvalido(string mensaje) =>
        Invalida("value_error", ["body"], $"Value error, {mensaje}");

    public void Validar()
    {
        if (_errores.Count > 0)
        {
            throw new EntradaInvalidaException(_errores);
        }
    }

    /// <returns>null si no trae valor o si no es un texto, que queda como error.</returns>
    private string? TextoEnviado(string campo, bool obligatorio) =>
        !TieneValor(campo, obligatorio, out var valor)
            ? null
            : LeerTexto(valor) ?? Error<string>("string_type", Loc(campo), "Input should be a valid string");

    private string? LargoMaximo(object[] loc, string texto, int maximo) =>
        texto.Length <= maximo ? texto : MuyLargo(loc, maximo);

    private string? MuyCorto(string campo, int minimo) =>
        Error<string>("string_too_short", Loc(campo), $"String should have at least {minimo} {Caracteres(minimo)}");

    private string? MuyLargo(object[] loc, int maximo) =>
        Error<string>("string_too_long", loc, $"String should have at most {maximo} {Caracteres(maximo)}");

    private bool TieneValor(string campo, bool obligatorio, out JsonElement valor)
    {
        if (!_cuerpo.TryGetProperty(campo, out valor))
        {
            if (obligatorio)
            {
                Error<object>("missing", Loc(campo), "Field required");
            }

            return false;
        }

        return obligatorio || valor.ValueKind != JsonValueKind.Null;
    }

    private bool EsNulo(string campo) =>
        _cuerpo.TryGetProperty(campo, out var valor) && valor.ValueKind == JsonValueKind.Null;

    private static string? LeerTexto(JsonElement valor)
    {
        if (valor.ValueKind != JsonValueKind.String)
        {
            return null;
        }

        try
        {
            return valor.GetString();
        }
        catch (InvalidOperationException) // Unicode incompleto, como "\ud800": no es un texto válido.
        {
            return null;
        }
    }

    private static DateOnly? LeerFecha(string? texto) =>
        DateOnly.TryParseExact(texto, FormatoFecha, CultureInfo.InvariantCulture, DateTimeStyles.None, out var fecha)
            ? fecha
            : null;

    private object[] Loc(string campo) => [.. _lugar, campo];

    private static string NombreDeElementos(int cantidad) => cantidad == 1 ? "item" : "items";

    private static string Caracteres(int cantidad) => cantidad == 1 ? "character" : "characters";

    private static EntradaInvalidaException Invalida(string tipo, object[] loc, string mensaje) =>
        new([new ErrorDeEntrada(tipo, loc, mensaje)]);

    private T? Error<T>(string tipo, object[] loc, string mensaje)
    {
        _errores.Add(new ErrorDeEntrada(tipo, loc, mensaje));
        return default;
    }
}
