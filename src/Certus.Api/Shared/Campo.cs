namespace Certus.Api.Shared;

/// <summary>Campo de un PATCH que puede vaciarse: <c>Campo&lt;T&gt;?</c> nulo significa que no se envió.</summary>
public readonly record struct Campo<T>(T Valor);

public static class CampoEnviado
{
    /// <summary>El valor enviado o, si no se envió, el que ya tenía.</summary>
    public static T O<T>(this Campo<T>? campo, T actual) => campo is { } enviado ? enviado.Valor : actual;
}
