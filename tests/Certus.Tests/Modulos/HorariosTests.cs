using Certus.Api.Modules.Horarios.Domain;
using Xunit;
using static Certus.Api.Modules.Horarios.Domain.TipoJornada;

namespace Certus.Tests.Modulos;

/// <summary>Reglas de la LFT sobre la jornada (arts. 58 a 69) y qué horario rige cada día.</summary>
public sealed class HorariosTests
{
    [Theory]
    [InlineData("08:00", "16:30", 30, false, 480, DIURNA)]
    [InlineData("08:00", "16:00", 30, true, 480, DIURNA)] // No puede salir en su descanso: cuenta (art. 64).
    [InlineData("06:00", "20:00", 120, false, 720, DIURNA)]
    [InlineData("05:59", "12:00", 30, false, 331, MIXTA)]
    [InlineData("14:00", "22:00", 30, false, 450, MIXTA)]
    [InlineData("16:00", "23:29", 30, false, 419, MIXTA)]
    [InlineData("16:00", "23:30", 30, false, 420, NOCTURNA)]
    [InlineData("16:00", "00:00", 30, false, 450, NOCTURNA)]
    [InlineData("22:00", "05:30", 30, false, 420, NOCTURNA)]
    [InlineData("04:00", "21:45", 480, false, 585, NOCTURNA)] // 2 h de madrugada y 1:45 de noche: se suman.
    public void Horas_y_tipo_de_jornada(
        string entrada, string salida, int descanso, bool cuenta, int minutos, TipoJornada tipo)
    {
        var jornada = Jornada(entrada, salida, descanso, cuenta);

        Assert.Equal((minutos, tipo), (jornada.MinutosTrabajados, jornada.Tipo));
    }

    [Theory]
    [InlineData("08:00", "08:00", 30, false)] // Ni 0 ni 24 horas.
    [InlineData("08:00", "16:00", 29, false)]
    [InlineData("08:00", "16:00", 480, false)] // Todo es descanso.
    [InlineData("08:00", "16:00", 481, true)]
    [InlineData("08:00", "20:31", 30, false)] // 12 horas y un minuto.
    [InlineData("08:00", "20:01", 30, true)]
    public void Una_jornada_imposible_o_prohibida_se_rechaza(string entrada, string salida, int descanso, bool cuenta) =>
        Assert.Throws<HorarioInvalidoException>(() => Jornada(entrada, salida, descanso, cuenta));

    [Theory]
    [InlineData("2026-12-14", 6, "16:30", true)] // 48 horas en 2026.
    [InlineData("2026-12-14", 6, "16:31", false)]
    [InlineData("2026-12-28", 6, "16:30", false)] // Termina en 2027: aplica el máximo de 46.
    [InlineData("2027-02-01", 6, "16:30", false)]
    [InlineData("2027-02-01", 6, "16:10", true)] // 46 horas.
    [InlineData("2028-02-07", 6, "16:10", false)]
    [InlineData("2028-02-07", 5, "17:18", true)] // 44 horas.
    [InlineData("2029-02-05", 5, "17:18", false)]
    [InlineData("2029-02-05", 5, "16:54", true)] // 42 horas.
    [InlineData("2030-02-04", 5, "16:54", false)]
    [InlineData("2035-02-05", 5, "16:30", true)] // 40 horas, desde 2030.
    [InlineData("2035-02-05", 5, "16:31", false)]
    public void Maximo_semanal_de_cada_anio(string lunes, int dias, string salida, bool permitido)
    {
        var semana = Semana(Fecha(lunes), dias, Jornada("08:00", salida));

        var error = Record.Exception(() => Revisar(semana));

        Assert.Equal(permitido, error is null);
        Assert.True(error is null or HorarioInvalidoException);
    }

    /// <summary>Cada semana cumple por separado: descansa el lunes de la primera y el domingo de la segunda.</summary>
    [Fact]
    public void No_se_trabajan_mas_de_seis_dias_seguidos()
    {
        var lunes = Fecha("2027-02-01");
        var corta = Jornada("08:00", "14:30");
        var seis = Dias(lunes, 14, fecha => fecha > lunes && fecha < lunes.AddDays(7) ? corta : null);
        var siete = Dias(lunes, 14, fecha => fecha > lunes && fecha < lunes.AddDays(8) ? corta : null);

        Assert.Null(Record.Exception(() => Revisar(seis)));
        Assert.Throws<HorarioInvalidoException>(() => Revisar(siete));
    }

    [Theory]
    [InlineData("05:30", true)]
    [InlineData("05:29", false)]
    public void Un_turno_no_empieza_antes_de_que_termine_el_anterior(string entrada, bool permitido)
    {
        var lunes = Fecha("2027-02-01");
        var dias = new[]
        {
            new DiaDeHorario(lunes, OrigenHorario.FIJO, Jornada("22:00", "05:30")),
            new DiaDeHorario(lunes.AddDays(1), OrigenHorario.CAMBIO, Jornada(entrada, "12:00")),
        };

        Assert.Equal(permitido, Record.Exception(() => Revisar(dias)) is null);
    }

    [Theory]
    [InlineData("08:00", "16:30", false)] // 8 horas, diurna.
    [InlineData("08:00", "16:31", true)]
    [InlineData("14:00", "22:00", false)] // 7.5 horas, mixta.
    [InlineData("13:59", "22:00", true)]
    [InlineData("22:00", "05:30", false)] // 7 horas, nocturna.
    [InlineData("22:00", "05:31", true)]
    public void Avisa_si_un_dia_pasa_del_maximo_de_su_tipo(string entrada, string salida, bool avisa)
    {
        var lunes = Fecha("2027-02-01");

        var avisos = Revisar(Semana(lunes, 1, Jornada(entrada, salida)));

        Assert.Equal(avisa ? [new Aviso(TipoAviso.JORNADA_LARGA, lunes)] : [], avisos);
    }

    [Fact]
    public void Avisa_si_se_trabaja_en_domingo_o_en_un_descanso_oficial()
    {
        var lunes = Fecha("2027-02-01");
        var domingo = lunes.AddDays(6);
        var dias = Dias(lunes, 7, fecha => fecha == lunes || fecha == domingo ? Jornada("08:00", "16:30") : null);

        // El martes también es descanso oficial, pero no se trabaja.
        var avisos = LimitesDeJornada.Avisos(dias, new HashSet<DateOnly> { lunes, lunes.AddDays(1) });

        Assert.Equal([new Aviso(TipoAviso.DESCANSO_OFICIAL, lunes), new Aviso(TipoAviso.DOMINGO, domingo)], avisos);
    }

    [Theory]
    [InlineData("16:10", true)] // 46 horas: el máximo de 2027, pero no el de 2028.
    [InlineData("15:50", false)] // 44 horas.
    public void Avisa_si_la_semana_excedera_el_maximo_del_anio_siguiente(string salida, bool avisa)
    {
        var lunes = Fecha("2027-02-01");

        var avisos = Revisar(Semana(lunes, 6, Jornada("08:00", salida)));

        Assert.Equal(avisa ? [new Aviso(TipoAviso.EXCEDERA_EL_PROXIMO_ANIO, lunes)] : [], avisos);
    }

    [Fact]
    public void Rige_el_cambio_del_dia_luego_la_temporal_y_luego_la_ultima_fija()
    {
        var (primera, segunda, temporal) = (Jornada("07:00", "15:00"), Jornada("08:00", "16:00"), Jornada("09:00", "17:00"));
        var vigente = new HorarioVigente(
            [
                Asignar(TodosLosDias(segunda), Fecha("2027-02-10"), hasta: null),
                Asignar(TodosLosDias(primera), Fecha("2027-02-02"), hasta: null),
                Asignar(TodosLosDias(temporal), Fecha("2027-02-08"), Fecha("2027-02-15")),
            ],
            [new CambioDeDia(Fecha("2027-02-12"), Jornada: null), new CambioDeDia(Fecha("2027-02-01"), primera)]);

        Assert.Equal(
            [
                new(Fecha("2027-01-31"), OrigenHorario.SIN_HORARIO, null),
                new(Fecha("2027-02-01"), OrigenHorario.CAMBIO, primera),
                new(Fecha("2027-02-02"), OrigenHorario.FIJO, primera),
            ],
            vigente.Entre(Fecha("2027-01-31"), Fecha("2027-02-02")));
        Assert.Equal(new(Fecha("2027-02-08"), OrigenHorario.TEMPORAL, temporal), vigente.Del(Fecha("2027-02-08")));
        Assert.Equal(new(Fecha("2027-02-12"), OrigenHorario.CAMBIO, null), vigente.Del(Fecha("2027-02-12")));
        Assert.Equal(new(Fecha("2027-02-15"), OrigenHorario.TEMPORAL, temporal), vigente.Del(Fecha("2027-02-15")));
        Assert.Equal(new(Fecha("2027-02-16"), OrigenHorario.FIJO, segunda), vigente.Del(Fecha("2027-02-16")));
    }

    [Fact]
    public void Los_dias_nuevos_de_un_horario_no_cambian_los_anteriores()
    {
        var (antes, despues) = (Jornada("08:00", "16:00"), Jornada("09:00", "17:00"));
        var horario = ConVersiones(
            [
                new DiasDeHorario(Fecha("2027-03-01"), new Dictionary<DayOfWeek, Jornada> { [DayOfWeek.Monday] = despues }),
                new DiasDeHorario(Fecha("2027-02-01"), new Dictionary<DayOfWeek, Jornada>
                {
                    [DayOfWeek.Monday] = antes,
                    [DayOfWeek.Sunday] = antes,
                }),
            ]);
        var vigente = new HorarioVigente([Asignar(horario, Fecha("2027-01-25"), hasta: null)], []);

        // El horario aún no tenía días: no se sabe si trabajaba, así que no cuenta como descanso.
        Assert.Equal(OrigenHorario.SIN_HORARIO, vigente.Del(Fecha("2027-01-31")).Origen);
        Assert.Equal(antes, vigente.Del(Fecha("2027-02-28")).Jornada);
        Assert.Equal(despues, vigente.Del(Fecha("2027-03-01")).Jornada);
        Assert.Equal(new(Fecha("2027-03-07"), OrigenHorario.FIJO, null), vigente.Del(Fecha("2027-03-07")));
    }

    /// <summary>Un cambio de horario vale por sí solo, pero también cuenta la semana que comparte con el anterior.</summary>
    [Theory]
    [InlineData("2027-03-08", 1, 5, true)] // En lunes: no comparten semana.
    [InlineData("2027-03-11", 2, 7, false)] // Lunes a miércoles y luego hasta el domingo: siete días seguidos.
    [InlineData("2027-03-11", 1, 5, true)]
    [InlineData("2027-02-28", 1, 5, false)] // Un día antes de hoy.
    [InlineData("2027-03-01", 1, 5, true)]
    [InlineData("2032-03-01", 1, 5, true)]
    [InlineData("2032-03-02", 1, 5, false)] // Más de cinco años después.
    public void Los_dias_de_un_horario_cambian_desde_hoy_y_sin_romper_la_ley(
        string desde, int primero, int ultimo, bool permitido)
    {
        var hoy = Fecha("2027-03-01");
        var horario = Horario.Nuevo("L-V", DiasDe(hoy, 1, 5), hoy);

        var error = Record.Exception(() => horario.ConDias(DiasDe(Fecha(desde), primero, ultimo), hoy));

        Assert.Equal(permitido, error is null);
        Assert.True(error is null or HorarioInvalidoException);
    }

    [Fact]
    public void Un_cambio_tambien_respeta_el_que_ya_estaba_programado()
    {
        var hoy = Fecha("2027-03-01");
        var horario = Horario.Nuevo("Base", DiasDe(hoy, 1, 5), hoy).ConDias(DiasDe(Fecha("2027-03-18"), 2, 6), hoy);

        // La semana del 15 trabajaría de lunes a miércoles y luego hasta el sábado: seis días. Con domingo previo, siete.
        Assert.Null(Record.Exception(() => horario.ConDias(DiasDe(Fecha("2027-03-08"), 1, 5), hoy)));
        Assert.Throws<HorarioInvalidoException>(() => horario.ConDias(Domingo(Fecha("2027-03-08")), hoy));

        static DiasDeHorario Domingo(DateOnly desde) => new(
            desde,
            new[] { DayOfWeek.Sunday, DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday }
                .ToDictionary(dia => dia, _ => Jornada("08:00", "14:30")));
    }

    /// <summary>Un horario que empezó en el pasado se revisa con la ley de hoy.</summary>
    [Fact]
    public void Un_horario_nuevo_cumple_el_maximo_vigente_y_se_revisa_por_anio()
    {
        var hoy = Fecha("2027-03-01");
        var horas46 = Jornada("08:00", "16:10");
        Horario Nuevo(string desde, Jornada jornada) => Horario.Nuevo("L-S", DiasDe(Fecha(desde), 1, 6, jornada), hoy);

        Assert.Throws<HorarioInvalidoException>(() => Nuevo("2020-01-01", Jornada("08:00", "16:30")));
        var horario = Nuevo("2020-01-01", horas46).ConDias(DiasDe(Fecha("2028-07-03"), 1, 5), hoy);

        Assert.Equal(0, horario.MinutosPorSemanaEn(2019));
        Assert.Equal(46 * 60, horario.MinutosPorSemanaEn(2027));
        Assert.Equal(46 * 60, horario.MinutosPorSemanaEn(2028)); // Hasta julio.
        Assert.Equal(30 * 60, horario.MinutosPorSemanaEn(2029));
        // El domingo por la noche alcanza al lunes de la semana siguiente.
        Assert.Throws<HorarioInvalidoException>(() => Horario.Nuevo(
            "Nocturno",
            new DiasDeHorario(hoy, new Dictionary<DayOfWeek, Jornada>
            {
                [DayOfWeek.Sunday] = Jornada("22:00", "05:30"),
                [DayOfWeek.Monday] = Jornada("05:00", "12:00"),
            }),
            hoy));
    }

    [Theory]
    [InlineData("2027-03-01", null, true)] // Desde hoy.
    [InlineData("2027-02-28", "2027-02-28", true)] // El primero puede empezar desde el alta.
    [InlineData("2027-02-27", "2027-02-28", false)]
    [InlineData("2027-02-28", null, false)] // Sin fecha de alta no se sabe si ya trabajaba.
    [InlineData("0001-01-01", "0001-01-01", false)]
    [InlineData("9999-12-31", null, false)]
    public void El_primer_horario_puede_empezar_desde_el_alta(string desde, string? alta, bool permitido)
    {
        var nueva = Asignar(L_V, Fecha(desde), hasta: null);

        var error = Record.Exception(() => SinHorario.Con(nueva, alta is null ? null : Fecha(alta), Hoy));

        Assert.Equal(permitido, error is null);
        Assert.True(error is null or HorarioInvalidoException);
    }

    [Fact]
    public void Una_asignacion_nueva_no_cambia_el_pasado_ni_se_encima()
    {
        var alta = Fecha("2020-01-01");
        var vigente = SinHorario.Con(Asignar(L_V, alta, hasta: null), alta, Hoy)
            .Con(Asignar(L_V, Fecha("2027-03-08"), Fecha("2027-03-14")), alta, Hoy);

        Assert.Throws<HorarioInvalidoException>(() => vigente.Con(Asignar(L_V, Hoy.AddDays(-1), hasta: null), alta, Hoy));
        Assert.Throws<HorarioInvalidoException>(
            () => vigente.Con(Asignar(L_V, Fecha("2027-03-20"), Fecha("2027-03-19")), alta, Hoy));
        Assert.Throws<AsignacionEncimadaException>(
            () => vigente.Con(Asignar(L_V, Fecha("2027-03-14"), Fecha("2027-03-20")), alta, Hoy));
        var conFija = vigente.Con(Asignar(L_V, Fecha("2027-03-10"), hasta: null), alta, Hoy); // Una fija sí convive con ella.
        Assert.Throws<AsignacionEncimadaException>(
            () => conFija.Con(Asignar(L_V, Fecha("2027-03-10"), hasta: null), alta, Hoy));
        vigente.Con(Asignar(L_V, Fecha("2027-03-15"), Fecha("2027-03-20")), alta, Hoy);

        // El horario todavía no tiene días en esa fecha.
        var futuro = ConVersiones([DiasDe(Fecha("2027-05-03"), 1, 5)]);
        Assert.Throws<HorarioInvalidoException>(() => vigente.Con(Asignar(futuro, Hoy, hasta: null), alta, Hoy));
    }

    /// <summary>De lunes a viernes son 40 horas; el máximo de 2027 es de 46.</summary>
    [Theory]
    [InlineData("14:30", true)]
    [InlineData("14:31", false)]
    public void Un_cambio_de_dia_cuenta_para_su_semana(string salidaDelSabado, bool permitido)
    {
        var cambio = new CambioDeDia(Fecha("2027-03-06"), Jornada("08:00", salidaDelSabado));

        var error = Record.Exception(() => ConFija(L_V).Con(cambio, Hoy));

        Assert.Equal(permitido, error is null);
        Assert.Throws<HorarioInvalidoException>(() => ConFija(L_V).Con(cambio with { Fecha = Hoy.AddDays(-1) }, Hoy));
    }

    /// <summary>Al quitar un descanso, vuelven las horas de un día que ya no caben.</summary>
    [Fact]
    public void Quitar_un_cambio_tambien_se_revisa()
    {
        var vigente = ConFija(L_V)
            .Con(new CambioDeDia(Fecha("2027-03-05"), Jornada: null), Hoy)
            .Con(new CambioDeDia(Fecha("2027-03-06"), Jornada("08:00", "16:30")), Hoy);

        Assert.Throws<HorarioInvalidoException>(() => vigente.SinCambio(Fecha("2027-03-05"), Hoy));
        Assert.Equal(OrigenHorario.FIJO, vigente.SinCambio(Fecha("2027-03-06"), Hoy).Del(Fecha("2027-03-06")).Origen);
        Assert.Throws<CambioNoEncontradoException>(() => vigente.SinCambio(Fecha("2027-03-04"), Hoy));
    }

    /// <summary>La temporal descansa lunes y martes; si termina en domingo, sigue la fija el lunes: diez días seguidos.</summary>
    [Fact]
    public void El_regreso_de_una_temporal_a_la_fija_tambien_cumple_la_ley()
    {
        var finDeSemana = ConVersiones([DiasDe(Hoy, 3, 7)]);
        var fija = ConFija(ConVersiones([DiasDe(Hoy, 1, 5)]));
        var temporal = Asignar(finDeSemana, Fecha("2027-03-08"), Fecha("2027-03-14"));

        Assert.Throws<HorarioInvalidoException>(() => fija.Con(temporal, alta: null, Hoy));

        var corta = temporal with { Hasta = Fecha("2027-03-13") };
        var vigente = fija.Con(corta, alta: null, Hoy);
        Assert.Throws<HorarioInvalidoException>(() => vigente.ConFinal(corta.Id, Fecha("2027-03-14"), Hoy));
        Assert.Equal(Fecha("2027-03-12"), vigente.ConFinal(corta.Id, Fecha("2027-03-12"), Hoy).Asignaciones[1].Hasta);
        Assert.Throws<HorarioInvalidoException>(() => vigente.ConFinal(corta.Id, Fecha("2027-03-07"), Hoy)); // Antes de empezar.
        Assert.Throws<HorarioInvalidoException>(() => vigente.ConFinal(corta.Id, Fecha("2027-03-20"), Fecha("2027-03-14"))); // Ya terminó.
        Assert.Throws<HorarioInvalidoException>(() => vigente.ConFinal(vigente.Asignaciones[0].Id, Fecha("2027-03-20"), Hoy));
        Assert.Single(vigente.Sin(corta.Id, Fecha("2027-03-08")).Asignaciones);
        Assert.Throws<HorarioInvalidoException>(() => vigente.Sin(corta.Id, Fecha("2027-03-09"))); // Ya empezó ayer.
    }

    /// <summary>Un horario de 46 horas valía en 2027. En 2028 ya no se asigna, pero a quien lo tiene se le puede corregir.</summary>
    [Fact]
    public void Quien_quedo_sobre_el_nuevo_maximo_se_puede_corregir()
    {
        var hoy = Fecha("2028-03-01"); // Miércoles.
        var largo = ConVersiones([DiasDe(Fecha("2027-03-01"), 1, 6, Jornada("08:00", "16:10"))]);
        var vigente = new HorarioVigente([Asignar(largo, Fecha("2027-03-01"), hasta: null)], []);

        Assert.Throws<HorarioInvalidoException>(() => SinHorario.Con(Asignar(largo, hoy, hasta: null), null, hoy));
        vigente.Con(Asignar(L_V, Fecha("2028-03-06"), hasta: null), null, hoy);
        vigente.Con(Asignar(L_V, Fecha("2028-03-06"), Fecha("2028-03-12")), null, hoy);
    }

    [Fact]
    public void Una_fija_termina_cuando_empieza_la_siguiente()
    {
        var largo = ConVersiones([DiasDe(Hoy, 1, 6, Jornada("08:00", "16:10"))]);
        var vigente = ConFija(largo).Con(Asignar(L_V, Fecha("2028-01-03"), hasta: null), null, Hoy);

        Assert.True(vigente.Excede(vigente.Asignaciones[0].IdHorario, 2028)); // El 1 y 2 de enero.
        Assert.False(vigente.Excede(vigente.Asignaciones[0].IdHorario, 2029));
        Assert.False(vigente.Excede(vigente.Asignaciones[1].IdHorario, 2028));
        Assert.True(vigente.Usa(vigente.Asignaciones[0].IdHorario, Fecha("2028-01-02")));
        Assert.False(vigente.Usa(vigente.Asignaciones[0].IdHorario, Fecha("2028-01-03")));
    }

    /// <summary>Quien trabaja un sábado extra solo cabe si el horario no crece.</summary>
    [Fact]
    public void Cambiar_un_horario_revisa_a_quien_lo_tiene()
    {
        var horario = ConVersiones([DiasDe(Hoy, 1, 5)]);
        var vigente = ConFija(horario).Con(new CambioDeDia(Fecha("2027-03-13"), Jornada("08:00", "16:30")), Hoy);
        IReadOnlyList<DiasDeHorario> Crecer(string desde) =>
            [.. horario.Versiones, DiasDe(Fecha(desde), 1, 5, Jornada("08:00", "16:30"))];

        Assert.Throws<HorarioInvalidoException>(
            () => vigente.ExigirCon(horario.Id, Crecer("2027-03-08"), Fecha("2027-03-08"), Hoy));
        vigente.ExigirCon(horario.Id, Crecer("2027-03-15"), Fecha("2027-03-15"), Hoy);
    }

    private static readonly DateOnly Hoy = Fecha("2027-03-01"); // Lunes.
    private static readonly Horario L_V =
        ConVersiones([DiasDe(Fecha("2020-01-01"), 1, 5, Jornada("08:00", "16:30"))]);
    private static readonly HorarioVigente SinHorario = new([], []);

    private static HorarioVigente ConFija(Horario horario) => new([Asignar(horario, Hoy, hasta: null)], []);

    private static Asignacion Asignar(Horario horario, DateOnly desde, DateOnly? hasta) =>
        new(Guid.NewGuid(), horario.Id, horario.Versiones, desde, hasta);

    /// <summary>Seis horas diarias: así ni seis días llegan al máximo semanal.</summary>
    private static DiasDeHorario DiasDe(DateOnly desde, int primero, int ultimo, Jornada? jornada = null) => new(
        desde,
        Enumerable.Range(primero, ultimo - primero + 1)
            .ToDictionary(DiaDeLaSemana.De, _ => jornada ?? Jornada("08:00", "14:30")));

    private static IReadOnlyList<Aviso> Revisar(IReadOnlyList<DiaDeHorario> dias)
    {
        LimitesDeJornada.Exigir(dias);
        return LimitesDeJornada.Avisos(dias, new HashSet<DateOnly>());
    }

    /// <summary>Trabaja los primeros días de la semana y descansa los demás.</summary>
    private static IReadOnlyList<DiaDeHorario> Semana(DateOnly lunes, int trabajados, Jornada jornada) =>
        Dias(lunes, 7, fecha => fecha < lunes.AddDays(trabajados) ? jornada : null);

    private static IReadOnlyList<DiaDeHorario> Dias(DateOnly desde, int cuantos, Func<DateOnly, Jornada?> jornada) =>
        [.. Enumerable.Range(0, cuantos).Select(desde.AddDays)
            .Select(fecha => new DiaDeHorario(fecha, OrigenHorario.FIJO, jornada(fecha)))];

    private static Horario TodosLosDias(Jornada jornada) =>
        ConVersiones([new DiasDeHorario(DateOnly.MinValue, Enum.GetValues<DayOfWeek>().ToDictionary(dia => dia, _ => jornada))]);

    private static Horario ConVersiones(IReadOnlyList<DiasDeHorario> versiones) =>
        new(Guid.NewGuid(), "Prueba", Activo: true, versiones);

    private static DateOnly Fecha(string fecha) => DateOnly.Parse(fecha);

    private static Jornada Jornada(string entrada, string salida, int descanso = 30, bool cuenta = false) =>
        new(TimeOnly.Parse(entrada), TimeOnly.Parse(salida), descanso, cuenta);
}
