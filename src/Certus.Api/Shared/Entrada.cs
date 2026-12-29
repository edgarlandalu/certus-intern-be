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
    private const string FormatoFecha = "yyyy-MM-dd";

    private readonly List<ErrorDeEntrada> _errores = [];
    private readonly JsonElement _cuerpo;

    private Entrada(JsonElement cuerpo) => _cuerpo = cuerpo;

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
                    "Input should be a valid dictionary or object to extract fields from");
        }
        catch (JsonException error)
        {
            throw Invalida("json_invalid", ["body", error.BytePositionInLine ?? 0], "JSON decode error");
        }
    }

    public DateOnly ParametroFecha(string nombre, string? valor)
    {
        object[] loc = ["query", nombre];
        if (valor is null)
        {
            return Error<DateOnly>("missing", loc, "Field required");
        }

        return LeerFecha(valor) ?? Error<DateOnly>("date_type", loc, "Input should be a valid date");
    }

    public Guid ParametroId(string nombre, string valor) =>
        Guid.TryParse(valor, out var id)
            ? id
            : Error<Guid>("uuid_parsing", ["path", nombre], "Input should be a valid UUID");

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
    public string? Texto(string campo, int maximo, int minimo = 0, bool obligatorio = false)
    {
        if (!TieneValor(campo, obligatorio, out var valor))
        {
            return null;
        }

        if (LeerTexto(valor)?.Trim() is not { } texto)
        {
            return Error<string>("string_type", ["body", campo], "Input should be a valid string");
        }

        if (texto.Length < minimo)
        {
            return Error<string>(
                "string_too_short", ["body", campo], $"String should have at least {minimo} {Caracteres(minimo)}");
        }

        return texto.Length <= maximo
            ? texto
            : Error<string>(
                "string_too_long", ["body", campo], $"String should have at most {maximo} {Caracteres(maximo)}");
    }

    public int? Entero(string campo, int minimo, int maximo, bool obligatorio = false)
    {
        if (!TieneValor(campo, obligatorio, out var valor))
        {
            return null;
        }

        object[] loc = ["body", campo];
        if (valor.ValueKind != JsonValueKind.Number)
        {
            return Error<int?>("int_type", loc, "Input should be a valid integer");
        }

        // Como double, un número enorme también se compara con el rango en lugar de fallar.
        var numero = valor.GetDouble();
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

    public Guid? Id(string campo, bool obligatorio = false)
    {
        if (!TieneValor(campo, obligatorio, out var valor))
        {
            return null;
        }

        return Guid.TryParse(LeerTexto(valor), out var id)
            ? id
            : Error<Guid?>("uuid_parsing", ["body", campo], "Input should be a valid UUID");
    }

    public DateOnly? Fecha(string campo, bool obligatorio = false)
    {
        if (!TieneValor(campo, obligatorio, out var valor))
        {
            return null;
        }

        return LeerFecha(LeerTexto(valor))
            ?? Error<DateOnly?>("date_type", ["body", campo], "Input should be a valid date");
    }

    public T? Opcion<T>(string campo, bool obligatorio = false) where T : struct, Enum
    {
        if (!TieneValor(campo, obligatorio, out var valor))
        {
            return null;
        }

        // Compara nombres porque Enum.TryParse también acepta números.
        var nombres = Enum.GetNames<T>();
        if (LeerTexto(valor) is { } texto && nombres.Contains(texto))
        {
            return Enum.Parse<T>(texto);
        }

        var opciones = nombres.Select(nombre => $"'{nombre}'").ToArray();
        return Error<T?>(
            "enum",
            ["body", campo],
            $"Input should be {string.Join(", ", opciones[..^1])} or {opciones[^1]}");
    }

    /// <summary>Un PATCH cambia al menos un campo y no vacía los obligatorios.</summary>
    public void ValidarCambios(string[] noNulos, string[] opcionales)
    {
        Validar();
        if (!noNulos.Concat(opcionales).Any(Tiene))
        {
            throw Invalida(
                "value_error", ["body"], "Value error, Debe proporcionar al menos un campo para actualizar");
        }

        if (noNulos.FirstOrDefault(EsNulo) is { } campo)
        {
            throw Invalida("value_error", ["body"], $"Value error, El campo {campo} no puede ser nulo");
        }
    }

    public void Validar()
    {
        if (_errores.Count > 0)
        {
            throw new EntradaInvalidaException(_errores);
        }
    }

    private bool TieneValor(string campo, bool obligatorio, out JsonElement valor)
    {
        if (!_cuerpo.TryGetProperty(campo, out valor))
        {
            if (obligatorio)
            {
                Error<object>("missing", ["body", campo], "Field required");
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

    private static string Caracteres(int cantidad) => cantidad == 1 ? "character" : "characters";

    private static EntradaInvalidaException Invalida(string tipo, object[] loc, string mensaje) =>
        new([new ErrorDeEntrada(tipo, loc, mensaje)]);

    private T? Error<T>(string tipo, object[] loc, string mensaje)
    {
        _errores.Add(new ErrorDeEntrada(tipo, loc, mensaje));
        return default;
    }
}
