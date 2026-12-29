namespace Certus.Api.Modules.Auth.Domain;

public sealed class TokenInvalidoException(string mensaje) : Exception(mensaje);
