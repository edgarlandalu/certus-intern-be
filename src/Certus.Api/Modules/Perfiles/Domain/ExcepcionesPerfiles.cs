namespace Certus.Api.Modules.Perfiles.Domain;

public sealed class PerfilNoEncontradoException(Guid id) : Exception($"Perfil con id {id} no encontrado");

public sealed class PerfilRepetidoException() : Exception("El nombre del perfil ya está registrado");

public sealed class PerfilEnUsoException() : Exception("El perfil está en uso por empleados; quítalo de ahí primero");

public sealed class PerfilReferenciaInexistenteException()
    : Exception("El departamento, puesto u oficina indicado no existe");
