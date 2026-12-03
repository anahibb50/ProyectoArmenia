using LigaArmenia.Domain.Rules;

namespace LigaArmenia.Application.Tests;

public sealed class ReglasVocaliaEquipoTests
{
    [Fact]
    public void El_vocal_de_las_8_es_el_visitante_de_las_10_y_el_ultimo_vuelve_al_primero()
    {
        var partidos = new[]
        {
            Partido("SENIOR_A", 8, 1, "Real Madrid", 2, "Barcelona"),
            Partido("SENIOR_B", 10, 3, "Manchester", 4, "Real Sociedad")
        };

        var asignaciones = ReglasVocaliaEquipo.Resolver(partidos);

        Assert.Equal(2, asignaciones.Count);
        Assert.Equal(4, asignaciones[0].EquipoResponsableId);
        Assert.Equal("Real Sociedad", asignaciones[0].EquipoResponsableNombre);
        Assert.Equal(2, asignaciones[1].EquipoResponsableId);
        Assert.Equal("Barcelona", asignaciones[1].EquipoResponsableNombre);
    }

    [Fact]
    public void Senior_A_y_B_se_cubren_entre_si_en_el_orden_del_dia()
    {
        var partidos = new[]
        {
            Partido("SENIOR_A", 8, 1, "A1", 2, "A2"),
            Partido("SENIOR_B", 10, 3, "B1", 4, "B2"),
            Partido("SENIOR_A", 12, 5, "A3", 6, "A4"),
            Partido("SENIOR_B", 14, 7, "B3", 8, "B4"),
            Partido("SENIOR_A", 16, 9, "A5", 10, "A6")
        };

        var asignaciones = ReglasVocaliaEquipo.Resolver(partidos);

        Assert.Equal(new long[] { 4, 6, 8, 10, 2 }, asignaciones.Select(a => a.EquipoResponsableId).ToArray());
    }

    [Fact]
    public void Infantil_no_cubre_un_partido_de_femenino()
    {
        var partidos = new[]
        {
            Partido("INFANTIL", 8, 1, "Inf 1", 2, "Inf 2"),
            Partido("FEMENINO", 10, 3, "Fem 1", 4, "Fem 2"),
            Partido("INFANTIL", 12, 5, "Inf 3", 6, "Inf 4"),
            Partido("FEMENINO", 14, 7, "Fem 3", 8, "Fem 4")
        };

        var asignaciones = ReglasVocaliaEquipo.Resolver(partidos).ToDictionary(a => a.PartidoId);

        Assert.Equal(6, asignaciones[108].EquipoResponsableId);
        Assert.Equal(2, asignaciones[112].EquipoResponsableId);
        Assert.Equal(8, asignaciones[110].EquipoResponsableId);
        Assert.Equal(4, asignaciones[114].EquipoResponsableId);
    }

    [Fact]
    public void Un_solo_partido_del_grupo_no_se_puede_delegar()
    {
        var partidos = new[]
        {
            Partido("INFANTIL", 8, 1, "Inf 1", 2, "Inf 2"),
            Partido("FEMENINO", 10, 3, "Fem 1", 4, "Fem 2")
        };

        Assert.Empty(ReglasVocaliaEquipo.Resolver(partidos));
    }

    private static PartidoVocaliaDia Partido(
        string codigo,
        int hora,
        long localId,
        string local,
        long visitanteId,
        string visitante)
    {
        return new PartidoVocaliaDia(
            100 + hora,
            codigo,
            new TimeOnly(hora, 0),
            localId,
            local,
            visitanteId,
            visitante,
            false,
            true);
    }
}
