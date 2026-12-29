using Certus.Api.Modules.Calendario.Domain;

namespace Certus.Api.Modules.Calendario.Application;

public sealed class CrearFecha(IFechasCalendario fechas)
{
    public async Task<FechaCalendarioDto> Ejecutar(DatosFecha datos, CancellationToken cancelacion)
    {
        var fecha = new FechaCalendario(Guid.NewGuid(), datos.Titulo, datos.Fecha, datos.Tipo, datos.Descripcion);
        await fechas.Crear(fecha, cancelacion);
        return FechaCalendarioDto.De(fecha);
    }
}

public sealed class EditarFecha(IFechasCalendario fechas)
{
    public async Task<FechaCalendarioDto> Ejecutar(Guid id, CambiosFecha cambios, CancellationToken cancelacion)
    {
        var actual = await fechas.Buscar(id, cancelacion) ?? throw new FechaCalendarioNoEncontradaException(id);
        var editada = actual with
        {
            Titulo = cambios.Titulo ?? actual.Titulo,
            Fecha = cambios.Fecha ?? actual.Fecha,
            Tipo = cambios.Tipo ?? actual.Tipo,
            Descripcion = cambios.Descripcion is { } descripcion ? descripcion.Valor : actual.Descripcion,
        };
        return await fechas.Actualizar(editada, cancelacion)
            ? FechaCalendarioDto.De(editada)
            : throw new FechaCalendarioNoEncontradaException(id);
    }
}

public sealed class BorrarFecha(IFechasCalendario fechas)
{
    public async Task Ejecutar(Guid id, CancellationToken cancelacion)
    {
        if (!await fechas.Borrar(id, cancelacion))
        {
            throw new FechaCalendarioNoEncontradaException(id);
        }
    }
}
