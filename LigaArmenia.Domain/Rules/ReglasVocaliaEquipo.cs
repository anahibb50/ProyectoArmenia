namespace LigaArmenia.Domain.Rules;

/// <summary>
/// Un partido del día, ya ordenable por hora, para calcular quién hace la vocalía.
/// </summary>
public sealed record PartidoVocaliaDia(
    long PartidoId,
    string CodigoCategoria,
    TimeOnly Hora,
    long EquipoLocalId,
    string EquipoLocalNombre,
    long EquipoVisitanteId,
    string EquipoVisitanteNombre,
    bool YaTieneVocal,
    bool PuedeModificarse);

/// <summary>
/// El equipo visitante del partido siguiente es quien pone el vocal.
/// </summary>
public sealed record AsignacionVocalia(
    long PartidoId,
    long EquipoResponsableId,
    string EquipoResponsableNombre,
    string DescripcionSiguiente);

/// <summary>
/// Sénior A y Sénior B se cubren entre sí. Infantil solo con Infantil
/// y Femenino solo con Femenino. El último partido del día lo cubre
/// el visitante del primero.
/// </summary>
public static class ReglasVocaliaEquipo
{
    public const string GrupoSenior = "SENIOR";

    public static string Grupo(string? codigoCategoria)
    {
        var codigo = (codigoCategoria ?? string.Empty).Trim().ToUpperInvariant();
        if (codigo is "SENIOR_A" or "SENIOR_B")
            return GrupoSenior;
        return codigo;
    }

    public static IReadOnlyList<AsignacionVocalia> Resolver(IReadOnlyList<PartidoVocaliaDia> partidos)
    {
        var resultado = new List<AsignacionVocalia>();
        foreach (var grupo in partidos.GroupBy(p => Grupo(p.CodigoCategoria)))
        {
            var orden = grupo.OrderBy(p => p.Hora).ThenBy(p => p.PartidoId).ToList();
            if (orden.Count < 2)
                continue;

            for (var i = 0; i < orden.Count; i++)
            {
                var actual = orden[i];
                if (actual.YaTieneVocal || !actual.PuedeModificarse)
                    continue;

                var siguiente = orden[(i + 1) % orden.Count];
                if (siguiente.EquipoVisitanteId == actual.EquipoLocalId ||
                    siguiente.EquipoVisitanteId == actual.EquipoVisitanteId)
                    continue;

                resultado.Add(new AsignacionVocalia(
                    actual.PartidoId,
                    siguiente.EquipoVisitanteId,
                    siguiente.EquipoVisitanteNombre,
                    $"{siguiente.Hora:HH:mm} · {siguiente.EquipoLocalNombre} vs {siguiente.EquipoVisitanteNombre}"));
            }
        }

        return resultado;
    }
}
