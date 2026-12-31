using Certus.Api.Modules.Vacaciones.Domain;
using Certus.Api.Shared;

namespace Certus.Api.Modules.Vacaciones.Application;

public sealed record TopeDto(int Anio, PeriodoTope Periodo, int? DiasPorPeriodo, int? DiasPorSolicitud)
{
    public static TopeDto De(TopePermiso tope) =>
        new(tope.Anio, tope.Periodo, tope.DiasPorPeriodo, tope.DiasPorSolicitud);
}

public sealed record MotivoDto(Guid Id, string Nombre, bool ConGoce, bool Activo, IReadOnlyList<TopeDto> Topes)
{
    public static MotivoDto De(MotivoPermiso motivo) =>
        new(motivo.Id, motivo.Nombre, motivo.ConGoce, motivo.Activo, [.. motivo.Topes.Select(TopeDto.De)]);
}

/// <param name="Usados">Días pendientes y aprobados del periodo actual; null si no hay tope por periodo.</param>
public sealed record MotivoDisponibleDto(
    Guid Id,
    string Nombre,
    bool ConGoce,
    bool Activo,
    IReadOnlyList<TopeDto> Topes,
    TopeDto? TopeVigente,
    DateOnly? PeriodoDesde,
    DateOnly? PeriodoHasta,
    int? Usados,
    int? Disponibles);

/// <summary>Los motivos con los días que le quedan a cada quien.</summary>
public sealed class ConsultarMotivos(IMotivosPermiso motivos, ISolicitudes solicitudes, TimeProvider reloj)
{
    public async Task<IReadOnlyList<MotivoDisponibleDto>> Ejecutar(
        UsuarioActual usuario, CancellationToken cancelacion)
    {
        var hoy = reloj.Hoy();
        var suyas = await solicitudes.DeEmpleado(usuario.IdEmpleado, cancelacion);
        return [.. (await motivos.Listar(cancelacion))
            .Where(motivo => motivo.Activo || usuario.AdministraMotivos)
            .Select(Disponible)];

        MotivoDisponibleDto Disponible(MotivoPermiso motivo)
        {
            var (id, nombre, conGoce, activo, topes) = MotivoDto.De(motivo);
            var vigente = motivo.TopeVigente(hoy.Year);
            var uso = motivo.Uso(hoy, suyas);
            return new MotivoDisponibleDto(
                id,
                nombre,
                conGoce,
                activo,
                topes,
                vigente is null ? null : TopeDto.De(vigente),
                uso?.Desde,
                uso?.Hasta,
                uso?.Usados,
                uso?.Disponibles);
        }
    }
}

public sealed class AdministrarMotivos(IMotivosPermiso motivos, ITransacciones transacciones, TimeProvider reloj)
{
    /// <summary>Se crea sin tope de días.</summary>
    public async Task<MotivoDto> Crear(string nombre, bool conGoce, CancellationToken cancelacion)
    {
        var motivo = new MotivoPermiso { Id = Guid.NewGuid(), Nombre = nombre, ConGoce = conGoce };
        await ExigirNombreLibre(motivo, cancelacion);
        await motivos.Crear(motivo, cancelacion);
        return MotivoDto.De(motivo);
    }

    /// <summary>Null conserva el valor.</summary>
    public async Task<MotivoDto> Editar(Guid id, string? nombre, bool? activo, CancellationToken cancelacion)
    {
        var motivo = await Existente(id, cancelacion);
        var editado = motivo with { Nombre = nombre ?? motivo.Nombre, Activo = activo ?? motivo.Activo };
        await ExigirNombreLibre(editado, cancelacion);
        await motivos.Editar(id, nombre, activo, cancelacion);
        return MotivoDto.De(editado);
    }

    /// <summary>Define los días desde un año; los años pasados quedan como historial.</summary>
    public async Task<MotivoDto> GuardarTope(Guid id, TopePermiso tope, CancellationToken cancelacion)
    {
        var motivo = await Existente(id, cancelacion);
        if (tope.Anio < reloj.Hoy().Year)
        {
            throw new VacacionesInvalidasException("No se pueden cambiar los topes de años pasados");
        }

        await transacciones.Ejecutar(() => motivos.GuardarTope(id, tope, cancelacion), cancelacion);
        return MotivoDto.De(motivo with
        {
            Topes = [.. motivo.Topes.Where(otro => otro.Anio != tope.Anio).Append(tope).OrderBy(otro => otro.Anio)],
        });
    }

    private async Task<MotivoPermiso> Existente(Guid id, CancellationToken cancelacion) =>
        await motivos.Buscar(id, cancelacion) ?? throw new MotivoNoEncontradoException(id);

    private async Task ExigirNombreLibre(MotivoPermiso motivo, CancellationToken cancelacion)
    {
        if ((await motivos.Listar(cancelacion)).Any(otro =>
            otro.Id != motivo.Id && otro.Nombre.Equals(motivo.Nombre, StringComparison.OrdinalIgnoreCase)))
        {
            throw new MotivoRepetidoException(motivo.Nombre);
        }
    }
}
