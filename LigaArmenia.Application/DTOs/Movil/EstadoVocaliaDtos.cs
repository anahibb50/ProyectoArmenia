namespace LigaArmenia.Application.DTOs.Movil;

public sealed record RevisionTecnicaResumenMovilDto(
    long RevisionId,
    long ReunionId,
    string Decision,
    string? TipoResultado,
    short? GolesLocalResueltos,
    short? GolesVisitanteResueltos,
    string? ObservacionesComisionTecnica,
    DateTime RevisadaEnUtc);

public sealed record EstadoVocaliaResponseDto(
    long VocaliaId,
    long PartidoId,
    Guid UuidSync,
    int Version,
    string EstadoSincronizacion,
    string EstadoVocalia,
    string EstadoPartido,
    DateTime? EnviadaRevisionEnUtc,
    DateTime UltimaActualizacionEnUtc,
    DateTime? AprobadaEnUtc,
    bool PuedeCorregirse,
    int? VersionParaCorreccion,
    string? ObservacionesComisionTecnica,
    RevisionTecnicaResumenMovilDto? UltimaRevision);
