namespace LigaArmenia.Application.DTOs.Movil;

public sealed record ArbitrosResumenMovilDto(
    string? Principal,
    string? Linea1,
    string? Linea2);

public sealed record PartidoPrecargaMovilDto(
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
    string? EtapaFormato,
    string Fase,
    string? GrupoFase,
    DateOnly? FechaProgramada,
    TimeOnly? HoraInicio,
    TimeOnly? HoraFin,
    string EstadoPartido,
    EquipoResumenMovilDto? EquipoResponsableVocalia,
    VocalResumenMovilDto? VocalDesignado,
    ArbitrosResumenMovilDto Arbitros);

public sealed record SancionVigenteMovilDto(
    long SancionId,
    string Estado,
    string? Articulo,
    string Motivo,
    short PartidosImpuestos,
    int PartidosCumplidos,
    int PartidosPendientes);

public sealed record JugadorPrecargaMovilDto(
    long JugadorEquipoId,
    long JugadorId,
    string Nombres,
    string CodigoQr,
    short? UltimoNumeroCamiseta,
    string EstadoInscripcion,
    bool ConsideradoJuvenil,
    bool HabilitadoNomina,
    bool HabilitadoParaPartido,
    IReadOnlyList<string> MotivosInhabilitacion,
    IReadOnlyList<SancionVigenteMovilDto> SancionesVigentes);

public sealed record EquipoPrecargaMovilDto(
    long Id,
    string Nombre,
    IReadOnlyList<JugadorPrecargaMovilDto> Jugadores);

public sealed record AlineacionExistenteMovilDto(
    long Id,
    Guid UuidSync,
    long EquipoId,
    long JugadorEquipoId,
    short NumeroCamiseta,
    bool Titular,
    bool Capitan,
    bool Participo,
    bool PresentoCarnet,
    short? MinutoEntrada,
    short? MinutoSalida);

public sealed record EventoExistenteMovilDto(
    long Id,
    Guid UuidSync,
    long EquipoId,
    long? JugadorEquipoId,
    long? JugadorRelacionadoId,
    string Tipo,
    short? Minuto,
    string? Motivo,
    string? Observaciones,
    bool Valido);

public sealed record VocaliaExistenteMovilDto(
    long VocaliaId,
    Guid UuidSync,
    int Version,
    string Estado,
    DateTime? InicioRealUtc,
    DateTime? FinRealUtc,
    string? ArbitroPrincipal,
    string? ArbitroLinea1,
    string? ArbitroLinea2,
    short? GolesLocalCancha,
    short? GolesVisitanteCancha,
    bool NoPresentoLocal,
    bool NoPresentoVisitante,
    string? InformeArbitro,
    string? InformeVocal,
    string? ObservacionesCapitanLocal,
    string? ObservacionesCapitanVisitante,
    string? IncidentesGenerales,
    DateTime? EnviadaRevisionEnUtc,
    DateTime? AprobadaEnUtc,
    IReadOnlyList<AlineacionExistenteMovilDto> Alineaciones,
    IReadOnlyList<EventoExistenteMovilDto> Eventos);

public sealed record CatalogosPrecargaMovilDto(
    IReadOnlyList<string> EstadosVocaliaRevision,
    IReadOnlyList<string> EstadosSancion,
    IReadOnlyList<string> TiposEventoConfirmados);

public sealed record PrecargaVocaliaResponseDto(
    DateTime GeneradoEnUtc,
    string VersionPrecarga,
    PartidoPrecargaMovilDto Partido,
    VocaliaExistenteMovilDto? VocaliaExistente,
    EquipoPrecargaMovilDto EquipoLocal,
    EquipoPrecargaMovilDto EquipoVisitante,
    CatalogosPrecargaMovilDto Catalogos);
