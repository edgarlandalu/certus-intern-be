using System.Text;
using Certus.Api.Modules.Empleados.Application;
using Certus.Api.Modules.Empleados.Domain;
using Certus.Api.Modules.Empleados.Presentation;
using Certus.Api.Shared;
using Microsoft.AspNetCore.Http;
using Xunit;

namespace Certus.Tests.Modulos;

/// <summary>Un gerente con permiso de edición; ninguna cuenta de las pruebas de contrato lo tiene.</summary>
public sealed class EmpleadosTests
{
    private static readonly Guid Area = Guid.NewGuid();
    private static readonly Guid OtraArea = Guid.NewGuid();
    private static readonly AlcanceEmpleados Gerente = new(EsRh: false, Guid.NewGuid(), new HashSet<Guid> { Area });
    private static readonly AlcanceEmpleados Rh = new(EsRh: true, Guid.NewGuid(), new HashSet<Guid>());

    private readonly EmpleadosEnMemoria _empleados = new();
    private readonly AdministrarEmpleados _administrar;

    public EmpleadosTests() =>
        _administrar = new AdministrarEmpleados(_empleados, new HayOtraDeRh(), new SinTransaccion(), TimeProvider.System);

    /// <summary>A las 19:00 del 4 de enero en Tijuana ya es día 5 en UTC.</summary>
    [Theory]
    [InlineData("2027-01-03", true)]
    [InlineData("2027-01-04", false)]
    public async Task La_fecha_de_nacimiento_es_anterior_a_hoy_en_Tijuana(string nacimiento, bool valida)
    {
        var peticion = new DefaultHttpContext().Request;
        peticion.Body = new MemoryStream(Encoding.UTF8.GetBytes($$"""{"fecha_nacimiento":"{{nacimiento}}"}"""));
        var reloj = new RelojFijo(DateTimeOffset.Parse("2027-01-05T03:00:00Z"));

        var error = await Record.ExceptionAsync(() => EmpleadosEntrada.LeerAlta(peticion, reloj, Cancelacion));

        Assert.Equal(valida, error is null);
        Assert.True(valida || error is EntradaInvalidaException);
    }

    [Fact]
    public async Task Un_gerente_solo_modifica_a_otros_de_su_area()
    {
        var propio = _empleados.Agregar(new Empleado { Id = Gerente.IdEmpleado, IdDepartamento = Area });
        var ajeno = _empleados.Agregar(new Empleado { Id = Guid.NewGuid(), IdDepartamento = OtraArea });
        var suyo = (await _administrar.Crear(EnDepartamento(Area), Gerente, Cancelacion)).Id;

        Assert.Equal("Ana", (await Editar(suyo, Nombre("Ana"), Gerente)).Nombre);
        foreach (var fuera in new Guid?[] { OtraArea, null })
        {
            await Assert.ThrowsAsync<EmpleadoFueraDeAlcanceException>(() =>
                _administrar.Crear(EnDepartamento(fuera), Gerente, Cancelacion));
            await Assert.ThrowsAsync<EmpleadoFueraDeAlcanceException>(() =>
                Editar(suyo, EnDepartamento(fuera), Gerente));
        }

        await Assert.ThrowsAsync<EmpleadoFueraDeAlcanceException>(() => Editar(propio, Nombre("Ana"), Gerente));
        await Assert.ThrowsAsync<EmpleadoFueraDeAlcanceException>(() =>
            _administrar.Borrar(propio, Gerente, Cancelacion));
        await Assert.ThrowsAsync<EmpleadoNoEncontradoException>(() => Editar(ajeno, EnDepartamento(Area), Gerente));
        await Assert.ThrowsAsync<EmpleadoNoEncontradoException>(() =>
            _administrar.Borrar(ajeno, Gerente, Cancelacion));

        await _administrar.Borrar(suyo, Gerente, Cancelacion);
        Assert.Null(await _empleados.Buscar(suyo, Cancelacion));
    }

    [Fact]
    public async Task Solo_RH_asigna_puestos()
    {
        var conPuesto = EnDepartamento(Area) with { IdPuesto = new(Guid.NewGuid()) };
        await Assert.ThrowsAsync<CambioReservadoException>(() => _administrar.Crear(conPuesto, Gerente, Cancelacion));
        var id = (await _administrar.Crear(conPuesto, Rh, Cancelacion)).Id;

        await Assert.ThrowsAsync<CambioReservadoException>(() =>
            Editar(id, new CambiosEmpleado { IdPuesto = new(null) }, Gerente));

        // Reenviar el mismo puesto no es un cambio.
        Assert.Equal("Ana", (await Editar(id, conPuesto with { Nombre = new("Ana") }, Gerente)).Nombre);
        Assert.Null((await Editar(id, new CambiosEmpleado { IdPuesto = new(null) }, Rh)).IdPuesto);
    }

    [Fact]
    public void Solo_RH_ve_los_datos_de_SAP()
    {
        var empleado = new Empleado
        {
            Id = Guid.NewGuid(),
            JsonEnvioAltaSap = "{}",
            JsonRespuestaAltaSap = "{}",
            EnvioBajaSap = "S",
            FechaEnvioBajaSap = DateTimeOffset.UnixEpoch,
            RespuestaBajaSap = "{}",
        };

        Assert.Equal(["{}", "{}", "S", DateTime.UnixEpoch, "{}"], DeSap(Rh));
        Assert.All(DeSap(Gerente with { IdEmpleado = empleado.Id }), Assert.Null);

        object?[] DeSap(AlcanceEmpleados alcance)
        {
            var visto = EmpleadoDto.De(empleado, alcance);
            return
            [
                visto.JsonEnvioAltaSap, visto.JsonRespuestaAltaSap, visto.EnvioBajaSap, visto.FechaEnvioBajaSap,
                visto.RespuestaBajaSap,
            ];
        }
    }

    private static CancellationToken Cancelacion => TestContext.Current.CancellationToken;

    private static CambiosEmpleado Nombre(string nombre) => new() { Nombre = new(nombre) };

    private static CambiosEmpleado EnDepartamento(Guid? id) => new() { IdDepartamento = new(id) };

    private Task<EmpleadoDto> Editar(Guid id, CambiosEmpleado cambios, AlcanceEmpleados alcance) =>
        _administrar.Editar(id, cambios, alcance, Cancelacion);

    private sealed class HayOtraDeRh : IProteccionDeRh
    {
        public Task ExigirOtraPersonaDeRh(Guid idEmpleado, CancellationToken cancelacion) => Task.CompletedTask;
    }

    private sealed class SinTransaccion : ITransacciones
    {
        public Task Ejecutar(Func<Task> accion, CancellationToken cancelacion) => accion();
    }

    private sealed class EmpleadosEnMemoria : IEmpleados
    {
        private readonly Dictionary<Guid, Empleado> _filas = [];

        public Guid Agregar(Empleado empleado)
        {
            _filas[empleado.Id] = empleado;
            return empleado.Id;
        }

        public Task<Listado<Empleado>> Listar(
            AlcanceEmpleados alcance, FiltroEmpleados filtro, Pagina pagina, CancellationToken cancelacion) =>
            throw new NotSupportedException();

        public Task<Empleado?> Buscar(Guid id, CancellationToken cancelacion) =>
            Task.FromResult(_filas.GetValueOrDefault(id));

        public Task Crear(Empleado empleado, CancellationToken cancelacion) => Task.FromResult(Agregar(empleado));

        public Task<bool> Actualizar(Empleado empleado, CancellationToken cancelacion) =>
            Task.FromResult(Agregar(empleado) != Guid.Empty);

        public Task<bool> Borrar(Guid id, CancellationToken cancelacion) => Task.FromResult(_filas.Remove(id));

        public Task<bool> TieneHistorial(Guid id, CancellationToken cancelacion) => Task.FromResult(false);
    }
}
