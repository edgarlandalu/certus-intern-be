using Certus.Api.Core;
using Certus.Api.Modules.Auth.Application;
using Certus.Api.Modules.Auth.Domain;
using Certus.Api.Modules.Calendario.Domain;
using Certus.Api.Modules.Roles.Domain;
using Certus.Api.Modules.Roles.Infrastructure;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace Certus.Tests.Modulos;

/// <summary>Reglas que las pruebas de contrato no alcanzan a cubrir.</summary>
public sealed class ReglasTests
{
    [Fact]
    public void Descansos_oficiales_de_la_LFT()
    {
        Assert.Equal(
            ["2027-01-01", "2027-02-01", "2027-03-15", "2027-05-01", "2027-09-16", "2027-11-15", "2027-12-25"],
            Fechas(2027));
        Assert.Contains("2030-10-01", Fechas(2030));

        static IEnumerable<string> Fechas(int anio) =>
            FechasCalculadas.DescansosOficiales(anio).Select(d => d.Fecha.ToString("yyyy-MM-dd"));
    }

    [Theory]
    [InlineData(NombreRol.RH, null, true)]
    [InlineData(NombreRol.EMPLEADO, null, false)]
    [InlineData(NombreRol.EMPLEADO, Permiso.CalendarioCrear, true)]
    [InlineData(NombreRol.RH, Permiso.CalendarioEditar, false)]
    public void Los_permisos_editados_sustituyen_a_los_del_rol_base(NombreRol rolBase, string? editado, bool esperado)
    {
        var guardado = new RolActivo
        {
            Nombre = "Rol",
            Base = rolBase,
            Permisos = editado is null ? null : $"""["retirado.ver", "{editado}"]""",
        };
        var rol = guardado.ARol();
        Assert.Equal(esperado, rol.Tiene(Permiso.CalendarioCrear));
        Assert.False(rol.Tiene("retirado.ver")); // Un permiso que ya no existe se ignora.
    }

    [Theory]
    [InlineData("0.0.0.0/0")]
    [InlineData("proxy")]
    public void No_arranca_si_confiaria_en_la_IP_que_mande_cualquiera(string redes)
    {
        var valores = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:Certus"] = "x",
            ["CORS_ORIGINS"] = "http://frontend.test",
            ["FASTAPI_URL"] = "http://fastapi.test",
            ["PROXIES_CONFIABLES"] = redes,
        }).Build();

        var error = Assert.Throws<InvalidOperationException>(() => Configuracion.Leer(valores));
        Assert.Contains("PROXIES_CONFIABLES", error.Message);
    }

    [Fact]
    public async Task Una_sesion_vencida_se_rechaza_y_se_borra()
    {
        var sesiones = new SesionesFalsas(new SesionGuardada(Guid.NewGuid(), DateTimeOffset.UtcNow, PuedeAcceder: true));

        var error = await Assert.ThrowsAsync<TokenInvalidoException>(() =>
            new ValidarSesion(sesiones, TimeProvider.System).Ejecutar("token", TestContext.Current.CancellationToken));

        Assert.Equal("Token expirado", error.Message);
        Assert.True(sesiones.Borrada);
    }

    private sealed class SesionesFalsas(SesionGuardada sesion) : ISesiones
    {
        public bool Borrada { get; private set; }

        public Task<SesionGuardada?> Buscar(string hashToken, CancellationToken cancelacion) =>
            Task.FromResult<SesionGuardada?>(sesion);

        public Task Borrar(string hashToken, CancellationToken cancelacion)
        {
            Borrada = true;
            return Task.CompletedTask;
        }
    }
}
