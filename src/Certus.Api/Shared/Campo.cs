namespace Certus.Api.Shared;

/// <summary>Campo de un PATCH que puede vaciarse: <c>Campo&lt;T&gt;?</c> nulo significa que no se envió.</summary>
public readonly record struct Campo<T>(T Valor);
