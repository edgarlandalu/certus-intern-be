using Certus.Api.Modules.Empleados.Domain;
using Certus.Api.Modules.Organizacion.Domain;
using Certus.Api.Modules.Perfiles.Domain;
using Certus.Api.Modules.Usuarios.Infrastructure;
using Certus.Api.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Certus.Api.Modules.Empleados.Infrastructure;

public sealed class RepositorioEmpleados(CertusDbContext db) : Repositorio<Empleado>(db), IEmpleados
{
    private readonly CertusDbContext _db = db;

    public Task<Listado<Empleado>> Listar(
        AlcanceEmpleados alcance, FiltroEmpleados filtro, Pagina pagina, CancellationToken cancelacion)
    {
        var consulta = Tabla.AsNoTracking();
        if (!alcance.EsRh)
        {
            var (propio, departamentos) = (alcance.IdEmpleado, alcance.DepartamentosACargo.ToArray());
            consulta = consulta.Where(e => e.Id == propio
                || (e.IdDepartamento != null && departamentos.Contains(e.IdDepartamento.Value)));
        }

        if (filtro.Buscar is not null)
        {
            consulta = consulta.ConPalabras(
                filtro.Buscar,
                e => (e.Nombre ?? "") + " " + (e.Paterno ?? "") + " " + (e.Materno ?? "") + " " + (e.Codigo ?? ""));
        }

        if (filtro.Estatus is not null)
        {
            consulta = consulta.Where(e => e.Estatus == filtro.Estatus);
        }

        if (filtro.IdDepartamento is not null)
        {
            consulta = consulta.Where(e => e.IdDepartamento == filtro.IdDepartamento);
        }

        return consulta
            .OrderBy(e => e.Paterno).ThenBy(e => e.Materno).ThenBy(e => e.Nombre).ThenBy(e => e.Id)
            .Paginar(pagina, cancelacion);
    }

    public override async Task<bool> Borrar(Guid id, CancellationToken cancelacion)
    {
        // Sus sesiones y su rol se borran en cascada.
        await _db.Set<UsuarioModel>().Where(u => u.IdEmpleado == id).ExecuteDeleteAsync(cancelacion);
        return await base.Borrar(id, cancelacion);
    }

    // SQL directo: revisa en una sola consulta tablas que son de otros módulos.
    public async Task<bool> TieneHistorial(Guid id, CancellationToken cancelacion) =>
        await _db.Database.SqlQuery<int>($"""
            SELECT CASE WHEN EXISTS (SELECT 1 FROM solicitudes_vacaciones WHERE id_empleado = {id})
                OR EXISTS (SELECT 1 FROM aprobaciones_vacaciones WHERE id_aprobador = {id})
                OR EXISTS (SELECT 1 FROM movimientos_vacaciones WHERE id_empleado = {id})
                OR EXISTS (SELECT 1 FROM detalle_departamentos_jefes WHERE id_empleado = {id})
                OR EXISTS (SELECT 1 FROM permisos_rol WHERE id_autor = {id})
                OR EXISTS (SELECT 1 FROM asignaciones_horario WHERE id_empleado = {id} OR id_autor = {id})
                OR EXISTS (SELECT 1 FROM cambios_horario WHERE id_empleado = {id} OR id_autor = {id})
                THEN 1 ELSE 0 END AS Value
            """).SingleAsync(cancelacion) == 1;

    protected override Exception Duplicado() => new CodigoRepetidoException();

    protected override Exception ReferenciaInexistente() => new EmpleadoReferenciaInexistenteException();

    protected override Exception EnUso(Guid id) => new EmpleadoConHistorialException(id);
}

public sealed class EmpleadoConfiguration : IEntityTypeConfiguration<Empleado>
{
    public void Configure(EntityTypeBuilder<Empleado> tabla)
    {
        tabla.ToTable("empleados");
        tabla.Property(e => e.Id).HasColumnName("id").ValueGeneratedNever();
        tabla.Property(e => e.Codigo).HasColumnName("codigo").HasMaxLength(10).IsUnicode(false);
        tabla.Property(e => e.Credencial).HasColumnName("credencial").HasMaxLength(15).IsUnicode(false);
        tabla.Property(e => e.Paterno).HasColumnName("paterno").HasMaxLength(50).IsUnicode(false);
        tabla.Property(e => e.Materno).HasColumnName("materno").HasMaxLength(50).IsUnicode(false);
        tabla.Property(e => e.Nombre).HasColumnName("nombre").HasMaxLength(50).IsUnicode(false);
        tabla.Property(e => e.Estatus).HasColumnName("estatus").HasMaxLength(1).IsUnicode(false);
        tabla.Property(e => e.Genero).HasColumnName("genero").HasMaxLength(1).IsUnicode(false);
        tabla.Property(e => e.FechaNacimiento).HasColumnName("fecha_nacimiento");
        tabla.Property(e => e.Alta).HasColumnName("alta");
        tabla.Property(e => e.AltaImss).HasColumnName("altaIMSS");
        tabla.Property(e => e.Baja).HasColumnName("baja");
        tabla.Property(e => e.BajaImss).HasColumnName("bajaIMSS");
        tabla.Property(e => e.Email).HasColumnName("email").HasMaxLength(150).IsUnicode(false);
        tabla.Property(e => e.CorreoEmpresarial).HasColumnName("correoEmpresarial").HasMaxLength(150).IsUnicode(false);
        tabla.Property(e => e.CorreoPersonal).HasColumnName("correoPersonal").HasMaxLength(150).IsUnicode(false);
        tabla.Property(e => e.Imagen).HasColumnName("imagen").IsUnicode(false);
        tabla.Property(e => e.IdDepartamento).HasColumnName("id_departamento");
        tabla.Property(e => e.IdPuesto).HasColumnName("id_puesto");
        tabla.Property(e => e.IdOficina).HasColumnName("id_oficina");
        tabla.Property(e => e.Contrato).HasColumnName("contrato");
        tabla.Property(e => e.IdPerfil).HasColumnName("id_perfil");
        tabla.Property(e => e.Fecha).HasColumnName("fecha");
        tabla.Property(e => e.Actualizacion).HasColumnName("actualizacion");
        tabla.Property(e => e.JsonEnvioAltaSap).HasColumnName("jsonEnvioAltaSap").IsUnicode(false);
        tabla.Property(e => e.JsonRespuestaAltaSap).HasColumnName("jsonRespuestaAltaSap").IsUnicode(false);
        tabla.Property(e => e.EnvioBajaSap).HasColumnName("envioBajaSap").HasMaxLength(1).IsUnicode(false);
        tabla.Property(e => e.FechaEnvioBajaSap).HasColumnName("fechaEnvioBajaSap");
        tabla.Property(e => e.RespuestaBajaSap).HasColumnName("respuestaBajaSap").IsUnicode(false);
        tabla.Referencia(typeof(Departamento), nameof(Empleado.IdDepartamento));
        tabla.Referencia(typeof(Puesto), nameof(Empleado.IdPuesto));
        tabla.Referencia(typeof(Oficina), nameof(Empleado.IdOficina));
        tabla.Referencia(typeof(Perfil), nameof(Empleado.IdPerfil));
        tabla.HasIndex(e => e.Codigo).IsUnique().HasDatabaseName("uq_empleados_codigo");
        tabla.HasIndex(e => e.IdDepartamento).HasDatabaseName("ix_empleados_id_departamento");
        tabla.HasIndex(e => e.IdOficina).HasDatabaseName("ix_empleados_id_oficina");
        tabla.HasIndex(e => e.IdPuesto).HasDatabaseName("ix_empleados_id_puesto");
    }
}
