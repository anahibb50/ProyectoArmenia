namespace LigaArmenia.Application.DTOs.Movil;

public sealed record EquipoResumenMovilDto(
    long Id,
    string Nombre);

public sealed record VocalResumenMovilDto(
    long VocalId,
    string Nombres);

public sealed record PartidoAsignadoMovilDto(
    long PartidoId,
    long TemporadaId,
    string Campeonato,
    short CategoriaId,
    string CategoriaCodigo,
    string CategoriaNombre,
    string Disciplina,
    string? Serie,
    short Etapa,
    string? EtapaNombre,
    string Fase,
    string? GrupoFase,
    DateOnly? FechaProgramada,
    TimeOnly? HoraInicio,
    TimeOnly? HoraFin,
    EquipoResumenMovilDto EquipoLocal,
    EquipoResumenMovilDto EquipoVisitante,
    EquipoResumenMovilDto? EquipoResponsableVocalia,
    VocalResumenMovilDto? VocalDesignado,
    string? ArbitroPrincipal,
    string EstadoPartido,
    long? VocaliaId,
    string? EstadoVocalia,
    int? VersionVocalia);

public sealed record PartidosAsignadosResponseDto(
    DateTime GeneradoEnUtc,
    IReadOnlyList<PartidoAsignadoMovilDto> Partidos);
