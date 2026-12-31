using Certus.Api.Modules.Vacaciones.Domain;
using Certus.Api.Shared;
using Xunit;
using static Certus.Api.Modules.Vacaciones.Domain.NivelAprobacion;

namespace Certus.Tests.Modulos;

/// <summary>Reglas que dependen de la fecha o que por HTTP necesitarían demasiadas personas.</summary>
public sealed class VacacionesTests
{
    private static readonly Guid Soporte = Guid.NewGuid();
    private static readonly Guid Desarrollo = Guid.NewGuid();

    [Theory]
    [InlineData(1, 12)]
    [InlineData(5, 20)]
    [InlineData(6, 22)]
    [InlineData(10, 22)]
    [InlineData(11, 24)]
    [InlineData(16, 26)]
    public void Dias_de_la_LFT(int anio, int dias) => Assert.Equal(dias, Saldo.DiasPorAnio(anio));

    [Theory]
    [InlineData("2020-05-10", "2026-05-09", 5)]
    [InlineData("2020-05-10", "2026-05-10", 6)]
    [InlineData("2027-01-01", "2026-05-10", 0)]
    public void Anios_cumplidos(string alta, string hoy, int anios) =>
        Assert.Equal(anios, Saldo.AniosCumplidos(DateOnly.Parse(alta), DateOnly.Parse(hoy)));

    [Fact]
    public void Reparte_desde_el_anio_mas_antiguo_y_omite_los_agotados()
    {
        Assert.Equal([(1, 3), (2, 2)], Repartir(new() { [2] = 14, [1] = 3 }));
        Assert.Equal([(2, 5)], Repartir(new() { [1] = 0, [2] = 14 }));
        Assert.Equal([(3, 5)], Repartir(new() { [1] = -2, [3] = 7 })); // RH corrigió el alta.
        Assert.Throws<SaldoInsuficienteException>(() => Repartir(new() { [1] = 4 }));

        static IReadOnlyList<(int, int)> Repartir(Dictionary<int, int> porAnio) => new Saldo(2, porAnio, 0).Repartir(5);
    }

    /// <summary>Del lunes 7 al domingo 13 de junio de 2027.</summary>
    [Fact]
    public void Se_cuentan_los_dias_que_trabaja_la_persona()
    {
        var lunes = new DateOnly(2027, 6, 7);
        var semana = new PeriodoSolicitado(lunes, lunes.AddDays(6));
        var sinDescansos = Descansos();
        var deLunesAViernes = Horario(0, 1, 2, 3, 4);

        Assert.Equal(6, semana.ContarLaborables(sinDescansos, new Dictionary<DateOnly, bool>()));
        Assert.Equal(5, semana.ContarLaborables(sinDescansos, deLunesAViernes));
        Assert.Equal(4, semana.ContarLaborables(Descansos(lunes), deLunesAViernes));
        Assert.Equal(5, semana.ContarLaborables(Descansos(lunes.AddDays(5)), deLunesAViernes)); // Ya descansaba ese día.
        Assert.Equal(2, semana.ContarLaborables(sinDescansos, Horario(5, 6))); // El domingo también cuenta.

        // Con horario solo desde el jueves: tres días de la regla general y dos del horario.
        var desdeElJueves = deLunesAViernes.Where(dia => dia.Key >= lunes.AddDays(3)).ToDictionary();
        Assert.Equal(5, semana.ContarLaborables(sinDescansos, desdeElJueves));

        var sabado = new PeriodoSolicitado(lunes.AddDays(5), lunes.AddDays(5));
        Assert.Equal(0, sabado.ContarLaborables(sinDescansos, deLunesAViernes));

        static HashSet<DateOnly> Descansos(params DateOnly[] fechas) => [.. fechas];

        Dictionary<DateOnly, bool> Horario(params int[] trabaja) =>
            Enumerable.Range(0, 7).ToDictionary(lunes.AddDays, dia => trabaja.Contains(dia));
    }

    /// <summary>A las 19:00 del 4 de enero en Tijuana ya es día 5 en UTC.</summary>
    [Theory]
    [InlineData("2027-01-05T03:00:00Z", "2027-01-04")]
    [InlineData("2027-07-05T06:59:00Z", "2027-07-04")]
    [InlineData("2027-07-05T07:00:00Z", "2027-07-05")]
    public void Hoy_es_el_dia_en_Tijuana(string momento, string dia) =>
        Assert.Equal(DateOnly.Parse(dia), new RelojFijo(DateTimeOffset.Parse(momento)).Hoy());

    [Theory]
    [InlineData(COORDINADOR, RolBase.COORDINADOR, true, true)]
    [InlineData(COORDINADOR, RolBase.COORDINADOR, false, false)]
    [InlineData(COORDINADOR, RolBase.GERENTE, true, false)]
    [InlineData(GERENTE, RolBase.GERENTE, true, true)]
    [InlineData(GERENTE, RolBase.GERENTE, false, false)]
    [InlineData(GERENCIA_GENERAL, RolBase.GERENCIA_GENERAL, false, true)]
    [InlineData(GERENCIA_GENERAL, RolBase.GERENTE, true, false)]
    [InlineData(RH, RolBase.RH, false, true)]
    [InlineData(RH, RolBase.GERENTE, true, false)]
    [InlineData(GERENTE_RH, RolBase.RH, true, true)]
    [InlineData(GERENTE_RH, RolBase.RH, false, false)]
    public void Cada_nivel_lo_resuelve_su_rol(NivelAprobacion nivel, RolBase rol, bool aCargo, bool puede)
    {
        var usuario = new UsuarioActual(Guid.NewGuid(), rol, new HashSet<Guid> { aCargo ? Soporte : Desarrollo });
        var encargados = new[] { RolBase.COORDINADOR, RolBase.GERENTE, RolBase.RH }.Select(r => new Encargado(Guid.NewGuid(), r));

        Assert.Equal(puede, usuario.PuedeResolver(nivel, Guid.NewGuid(), Soporte, encargados));
        Assert.False(usuario.PuedeResolver(nivel, usuario.IdEmpleado, Soporte, encargados));
        Assert.Equal(
            puede && nivel is GERENCIA_GENERAL or RH && rol is not RolBase.GERENTE,
            usuario.PuedeResolver(nivel, Guid.NewGuid(), null, encargados));
    }

    [Fact]
    public void El_encargado_que_solicita_no_cuenta_como_encargado()
    {
        var coordinador = Guid.NewGuid();
        var direccion = new UsuarioActual(Guid.NewGuid(), RolBase.GERENCIA_GENERAL, new HashSet<Guid>());
        Encargado[] encargados = [new(coordinador, RolBase.GERENTE)];

        Assert.True(direccion.PuedeResolver(GERENTE, coordinador, Soporte, encargados));
        Assert.False(direccion.PuedeResolver(GERENTE, Guid.NewGuid(), Soporte, encargados));
        Assert.Equal([GERENCIA_GENERAL], RutaDeAprobacion.Definir(RolBase.RH, false, new HashSet<RolBase>()));
    }
}
