namespace LigaArmenia.Domain.Constants;

/// <summary>
/// Constantes confirmadas directamente contra las restricciones CHECK
/// del esquema ldbla en Supabase para el módulo móvil de vocalías.
/// </summary>
public static class VocaliaMovilReglas
{
    // Límites confirmados en BD
    public const short MinNumeroCamiseta = 1;
    public const short MaxNumeroCamiseta = 99;
    public const int MaxLongitudArbitro = 170;
    public const int MaxLongitudMotivoEvento = 250;
    public const int MaxLongitudTextoLargo = 4000;

    // Tipos de evento permitidos en ldbla.eventos_partido.tipo
    public const string EventoGol = "GOL";
    public const string EventoAutogol = "AUTOGOL";
    public const string EventoAmarilla = "AMARILLA";
    public const string EventoRoja = "ROJA";
    public const string EventoDobleAmarilla = "DOBLE_AMARILLA";
    public const string EventoSustitucion = "SUSTITUCION";
    public const string EventoIncidente = "INCIDENTE";

    public static readonly IReadOnlyList<string> TiposEvento = Array.AsReadOnly(new[]
    {
        EventoGol,
        EventoAutogol,
        EventoAmarilla,
        EventoRoja,
        EventoDobleAmarilla,
        EventoSustitucion,
        EventoIncidente
    });

    public static readonly IReadOnlySet<string> TiposEventoSet = new HashSet<string>(
        TiposEvento,
        StringComparer.Ordinal);

    // Estados permitidos en ldbla.partidos.estado
    public const string PartidoBorrador = "BORRADOR";
    public const string PartidoProgramado = "PROGRAMADO";
    public const string PartidoEnJuego = "EN_JUEGO";
    public const string PartidoPendienteRevision = "PENDIENTE_REVISION";
    public const string PartidoEnRevision = "EN_REVISION";
    public const string PartidoObservado = "OBSERVADO";
    public const string PartidoAprobado = "APROBADO";
    public const string PartidoDiferido = "DIFERIDO";
    public const string PartidoSuspendido = "SUSPENDIDO";
    public const string PartidoAnulado = "ANULADO";

    public static readonly IReadOnlyList<string> EstadosPartido = Array.AsReadOnly(new[]
    {
        PartidoBorrador,
        PartidoProgramado,
        PartidoEnJuego,
        PartidoPendienteRevision,
        PartidoEnRevision,
        PartidoObservado,
        PartidoAprobado,
        PartidoDiferido,
        PartidoSuspendido,
        PartidoAnulado
    });

    // Estados de partido cerrados o no habilitados para crear una vocalía nueva
    public static readonly IReadOnlySet<string> EstadosPartidoCerrados = new HashSet<string>(
        new[]
        {
            PartidoAprobado,
            PartidoAnulado,
            PartidoSuspendido
        },
        StringComparer.OrdinalIgnoreCase);

    // Estados permitidos en ldbla.vocalias.estado
    public const string VocaliaBorrador = "BORRADOR";
    public const string VocaliaPendienteRevision = "PENDIENTE_REVISION";
    public const string VocaliaEnRevision = "EN_REVISION";
    public const string VocaliaObservada = "OBSERVADA";
    public const string VocaliaAprobada = "APROBADA";

    public static readonly IReadOnlyList<string> EstadosVocalia = Array.AsReadOnly(new[]
    {
        VocaliaBorrador,
        VocaliaPendienteRevision,
        VocaliaEnRevision,
        VocaliaObservada,
        VocaliaAprobada
    });

    public static bool EsTipoEventoValido(string? tipo) =>
        !string.IsNullOrWhiteSpace(tipo) && TiposEventoSet.Contains(tipo.Trim().ToUpperInvariant());

    public static bool TextoSinControlesInvalidos(string? texto, bool multilinea = false) =>
        texto is null || !texto.Any(c => char.IsControl(c) && !(multilinea && c is ('\r' or '\n' or '\t')));
}
