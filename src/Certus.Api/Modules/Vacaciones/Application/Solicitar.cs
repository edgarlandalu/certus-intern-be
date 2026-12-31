using Certus.Api.Modules.Vacaciones.Domain;
using Certus.Api.Shared;

namespace Certus.Api.Modules.Vacaciones.Application;

public sealed record NuevaSolicitud(PeriodoSolicitado Periodo, string? Comentario, Guid? IdMotivo);

/// <summary>Las vacaciones consumen el saldo; los permisos, los días que permite su motivo.</summary>
public sealed class Solicitar(
    ISolicitudes solicitudes,
    IMotivosPermiso motivos,
    IPlantilla plantilla,
    ContarDias contarDias,
    ConsultarSaldo consultarSaldo,
    ITransacciones transacciones,
    TimeProvider reloj)
{
    public async Task<Solicitud> Ejecutar(UsuarioActual usuario, NuevaSolicitud datos, CancellationToken cancelacion)
    {
        var motivo = datos.IdMotivo is { } idMotivo ? await MotivoDisponible(idMotivo, cancelacion) : null;
        var periodo = datos.Periodo;
        periodo.Validar(reloj.Hoy(), esPermiso: motivo is not null);
        var dias = await contarDias.Ejecutar(usuario.IdEmpleado, periodo, cancelacion);
        if (dias == 0)
        {
            throw new VacacionesInvalidasException("El rango no incluye ningún día laborable");
        }

        // Antes del bloqueo: leer a otros empleados con uno bloqueado haría que dos solicitudes se esperen entre sí.
        var ruta = await DefinirRuta(usuario, exigirAlta: motivo is null, cancelacion);

        var solicitud = new Solicitud
        {
            Id = Guid.NewGuid(),
            IdEmpleado = usuario.IdEmpleado,
            FechaInicio = periodo.Inicio,
            FechaFin = periodo.Fin,
            Dias = dias,
            CreadaEn = reloj.GetUtcNow(),
            Comentario = datos.Comentario,
            IdMotivo = motivo?.Id,
            Aprobaciones = [.. ruta.Select((nivel, indice) => new Aprobacion(Guid.NewGuid(), indice + 1, nivel))],
        };
        await transacciones.Ejecutar(
            async () =>
            {
                await solicitudes.BloquearEmpleado(usuario.IdEmpleado, cancelacion);
                await ExigirDisponibles(solicitud, periodo, motivo, cancelacion);
                await solicitudes.Crear(solicitud, cancelacion);
            },
            cancelacion);
        return solicitud;
    }

    private async Task<MotivoPermiso> MotivoDisponible(Guid id, CancellationToken cancelacion)
    {
        var motivo = await motivos.Buscar(id, cancelacion) ?? throw new MotivoNoEncontradoException(id);
        return motivo.Activo
            ? motivo
            : throw new VacacionesInvalidasException($"El motivo {motivo.Nombre} ya no está disponible");
    }

    private async Task<IReadOnlyList<NivelAprobacion>> DefinirRuta(
        UsuarioActual usuario, bool exigirAlta, CancellationToken cancelacion)
    {
        var empleado = await plantilla.Buscar(usuario.IdEmpleado, cancelacion)
            ?? throw new SolicitanteNoEncontradoException(usuario.IdEmpleado);
        if (exigirAlta)
        {
            ConsultarSaldo.ExigirAlta(empleado);
        }

        if (empleado.IdDepartamento is null && usuario.Rol is not RolBase.GERENCIA_GENERAL)
        {
            throw new DatosIncompletosException("El empleado no tiene departamento; RH debe asignarlo");
        }

        var encargados = (await plantilla.EncargadosDe(empleado.IdDepartamento, cancelacion))
            .Where(encargado => encargado.IdEmpleado != usuario.IdEmpleado)
            .Select(encargado => encargado.Rol)
            .ToHashSet();
        var ruta = RutaDeAprobacion.Definir(usuario.Rol, usuario.EstaACargo(empleado.IdDepartamento), encargados);
        return !ruta.Contains(NivelAprobacion.GERENCIA_GENERAL) || await plantilla.HayGerenciaGeneral(cancelacion)
            ? ruta
            : throw new DatosIncompletosException(
                "Nadie tiene el rol de Gerencia General para aprobar; RH debe asignarlo");
    }

    private async Task ExigirDisponibles(
        Solicitud solicitud, PeriodoSolicitado periodo, MotivoPermiso? motivo, CancellationToken cancelacion)
    {
        var previas = await solicitudes.DeEmpleado(solicitud.IdEmpleado, cancelacion);
        if (previas.Any(previa => previa.SeEncima(periodo.Inicio, periodo.Fin)))
        {
            throw new SolicitudEncimadaException();
        }

        if (motivo is not null)
        {
            motivo.ExigirTope(periodo, solicitud.Dias, previas);
            return;
        }

        var saldo = await consultarSaldo.Ejecutar(solicitud.IdEmpleado, cancelacion);
        if (solicitud.Dias > saldo.Disponibles)
        {
            throw new SaldoInsuficienteException(solicitud.Dias, saldo.Disponibles);
        }
    }
}
