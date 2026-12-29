namespace Certus.Api.Modules.Roles.Domain;

public sealed class AccesoDenegadoException(string mensaje) : Exception(mensaje);
