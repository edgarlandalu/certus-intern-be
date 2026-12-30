namespace Certus.Api.Modules.Empleados.Domain;

/// <summary>A quién ve y qué puede cambiar el usuario actual.</summary>
public sealed record AlcanceEmpleados(bool EsRh, Guid IdEmpleado, IReadOnlySet<Guid> DepartamentosACargo)
{
    /// <summary>RepositorioEmpleados.Listar aplica la misma regla en la consulta.</summary>
    public bool Ve(Guid idEmpleado, Guid? idDepartamento) =>
        EsRh || EsPropio(idEmpleado) || (idDepartamento is { } id && DepartamentosACargo.Contains(id));

    /// <summary>Solo RH cambia su propio expediente, salvo los datos laborales.</summary>
    public bool Modifica(Guid idEmpleado, Guid? idDepartamento) =>
        EsRh || (!EsPropio(idEmpleado) && Ve(idEmpleado, idDepartamento));

    /// <summary>Nadie cambia los suyos: el alta da vacaciones; el puesto y el departamento dan acceso.</summary>
    public bool ModificaDatosLaborales(Guid idEmpleado) => !EsPropio(idEmpleado);

    /// <summary>Un puesto puede llevar una jefatura, que decide a quién ve su ocupante.</summary>
    public bool AsignaPuestos => EsRh;

    public bool VeDatosPersonales(Guid idEmpleado) => EsRh || EsPropio(idEmpleado);

    public bool VeDatosDeSap => EsRh;

    public bool EsPropio(Guid idEmpleado) => idEmpleado == IdEmpleado;
}
