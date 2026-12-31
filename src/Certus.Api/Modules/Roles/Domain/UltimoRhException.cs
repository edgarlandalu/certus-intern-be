namespace Certus.Api.Modules.Roles.Domain;

public sealed class UltimoRhException()
    : Exception("Es la última persona de RH con acceso; da ese rol y acceso a otra antes de continuar");
