using LigaArmenia.Domain.Constants;
namespace LigaArmenia.Application.DTOs.Reuniones;

public sealed record ReunionItemDto(long Id, DateOnly Fecha, string Tipo, string? NumeroActa, string? Observaciones);
public sealed record NuevaReunionDto(DateOnly Fecha, string Tipo, string NumeroActa, string? Observaciones);
public sealed record ReunionPanelDto(IReadOnlyList<string> Tipos, IReadOnlyList<ReunionItemDto> Actas, bool PuedeRevisar);
public sealed record VocaliaRevisionDto(long Id, long PartidoId, DateOnly? Fecha, string Local, string Visitante,
    string Estado, short? GolesLocal, short? GolesVisitante, string? Incidentes);
public sealed record VocaliaRevisionDetalleDto(long Id, string Local, string Visitante, string Estado,
    short? GolesLocalCancha, short? GolesVisitanteCancha, short? GolesLocalOficial, short? GolesVisitanteOficial,
    string? InformeArbitro, string? InformeVocal, string? Incidentes, string? ObservacionesLocal, string? ObservacionesVisitante, int Version,
    bool NoPresentoLocal, bool NoPresentoVisitante)
{
    public bool PuedeResolver => Estado is ReunionReglas.PendienteRevision or ReunionReglas.EnRevision;
    public bool NoHizoVocalia { get; init; }
    public bool MalaVocalia { get; init; }
    public string? PagosDeudasNotas { get; init; }
    public IReadOnlyList<IncidenciaSuspensionDto> IncidenciasSuspension { get; init; } = [];
}

public sealed record IncidenciaSuspensionDto(long SancionId, string Jugador, string Equipo);

public sealed record ResolverVocaliaDto(long VocaliaId, int Version, long ReunionId, string Decision,
    short? GolesLocal, short? GolesVisitante, string? TipoResultado, string Fundamento);
public sealed record RevisionHistorialDto(long Id, long ReunionId, string Decision, short? GolesLocal,
    short? GolesVisitante, string? TipoResultado, string? Fundamento, DateTime Fecha, long? UsuarioId);
