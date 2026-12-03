using LigaArmenia.Domain.Constants;

namespace LigaArmenia.Domain.Rules;

public static class CalendarioReglas
{
    public const string TodosContraTodos = "TODOS_CONTRA_TODOS";
    public const string Cuadrangulares = "CUADRANGULARES";
    public const string Eliminacion = "ELIMINACION";
    public const string Regular = "REGULAR";
    public const string Cuadrangular = "CUADRANGULAR";
    public const string Semifinal = "SEMIFINAL";
    public const string Final = "FINAL";
    public const string TercerPuesto = "TERCER_PUESTO";
    public const string DescansoRotacion = "ROTACION_2_JUEGA_1_DESCANSA";
    public const string CanchaSenior = "SENIOR";
    public const string CanchaFormativa = "FORMATIVA";

    public const string MotivoReemplazo = "Cambio de equipos";
    public static readonly TimeOnly Apertura = new(8, 0);
    public static readonly TimeOnly Cierre = new(18, 0);

    public static bool PuedeEditar(string estado) => estado is VocaliaMovilReglas.PartidoBorrador
        or VocaliaMovilReglas.PartidoProgramado or VocaliaMovilReglas.PartidoDiferido;

    public static bool EsFinDeSemana(DateOnly fecha) =>
        fecha.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday;

    public static DateOnly Sabado(DateOnly fecha) =>
        fecha.DayOfWeek == DayOfWeek.Sunday ? fecha.AddDays(-1) : fecha;

    public static string CanchaDe(string codigoCategoria) =>
        codigoCategoria is "SENIOR_A" or "SENIOR_B" ? CanchaSenior : CanchaFormativa;

    public static int TurnoDeCancha(string codigoCategoria) =>
        codigoCategoria is "SENIOR_B" or "FEMENINO" ? 1 : 0;

    public static string NombreCancha(string codigoCategoria) =>
        CanchaDe(codigoCategoria) == CanchaSenior
            ? "Cancha sénior"
            : "Cancha infantil y femenino";

    public static (long Menor, long Mayor) Par(long local, long visitante) =>
        local < visitante ? (local, visitante) : (visitante, local);

    public static IEnumerable<IReadOnlyList<(long Local, long Visitante)>> Jornadas(IReadOnlyList<long> equipos)
    {
        var rueda = equipos.Select(id => (long?)id).ToList();
        if (rueda.Count % 2 != 0)
            rueda.Add(null);

        for (var jornada = 0; jornada < rueda.Count - 1; jornada++)
        {
            var partidos = new List<(long, long)>();
            for (var posicion = 0; posicion < rueda.Count / 2; posicion++)
            {
                var local = rueda[posicion];
                var visitante = rueda[rueda.Count - 1 - posicion];
                if (local.HasValue && visitante.HasValue)
                    partidos.Add((posicion + jornada) % 2 == 0
                        ? (local.Value, visitante.Value)
                        : (visitante.Value, local.Value));
            }

            yield return partidos;
            var ultimo = rueda[^1];
            rueda.RemoveAt(rueda.Count - 1);
            rueda.Insert(1, ultimo);
        }
    }
}
