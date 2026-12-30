using Certus.Api.Modules.Empleados.Domain;
using Certus.Api.Shared;

namespace Certus.Api.Modules.Empleados.Application;

/// <summary>Campos enviados al crear o editar; null significa «no se envió».</summary>
public sealed record CambiosEmpleado
{
    public Campo<string?>? Codigo { get; init; }
    public Campo<string?>? Credencial { get; init; }
    public Campo<string?>? Paterno { get; init; }
    public Campo<string?>? Materno { get; init; }
    public Campo<string?>? Nombre { get; init; }
    public Campo<string?>? Estatus { get; init; }
    public Campo<string?>? Genero { get; init; }
    public Campo<DateOnly?>? FechaNacimiento { get; init; }
    public Campo<DateTimeOffset?>? Alta { get; init; }
    public Campo<DateTimeOffset?>? AltaImss { get; init; }
    public Campo<DateTimeOffset?>? Baja { get; init; }
    public Campo<DateTimeOffset?>? BajaImss { get; init; }
    public Campo<string?>? Email { get; init; }
    public Campo<string?>? CorreoEmpresarial { get; init; }
    public Campo<string?>? CorreoPersonal { get; init; }
    public Campo<string?>? Imagen { get; init; }
    public Campo<Guid?>? IdDepartamento { get; init; }
    public Campo<Guid?>? IdPuesto { get; init; }
    public Campo<Guid?>? IdOficina { get; init; }
    public Campo<short?>? Contrato { get; init; }
    public Campo<Guid?>? IdPerfil { get; init; }

    public Empleado AplicarA(Empleado actual) => actual with
    {
        Codigo = Codigo.O(actual.Codigo),
        Credencial = Credencial.O(actual.Credencial),
        Paterno = Paterno.O(actual.Paterno),
        Materno = Materno.O(actual.Materno),
        Nombre = Nombre.O(actual.Nombre),
        Estatus = Estatus.O(actual.Estatus),
        Genero = Genero.O(actual.Genero),
        FechaNacimiento = FechaNacimiento.O(actual.FechaNacimiento),
        Alta = Alta.O(actual.Alta),
        AltaImss = AltaImss.O(actual.AltaImss),
        Baja = Baja.O(actual.Baja),
        BajaImss = BajaImss.O(actual.BajaImss),
        Email = Email.O(actual.Email),
        CorreoEmpresarial = CorreoEmpresarial.O(actual.CorreoEmpresarial),
        CorreoPersonal = CorreoPersonal.O(actual.CorreoPersonal),
        Imagen = Imagen.O(actual.Imagen),
        IdDepartamento = IdDepartamento.O(actual.IdDepartamento),
        IdPuesto = IdPuesto.O(actual.IdPuesto),
        IdOficina = IdOficina.O(actual.IdOficina),
        Contrato = Contrato.O(actual.Contrato),
        IdPerfil = IdPerfil.O(actual.IdPerfil),
    };
}
