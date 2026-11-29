namespace LigaArmenia.Application.DTOs.Movil;

public sealed class AlineacionSincronizarDto
{
    public Guid UuidSync { get; set; }
    public long EquipoId { get; set; }
    public long JugadorEquipoId { get; set; }
    public short NumeroCamiseta { get; set; }
    public bool Titular { get; set; }
    public bool Capitan { get; set; }
    public bool Participo { get; set; }
    public bool PresentoCarnet { get; set; } = true;
    public short? MinutoEntrada { get; set; }
    public short? MinutoSalida { get; set; }
}

public sealed class EventoSincronizarDto
{
    public Guid UuidSync { get; set; }
    public long EquipoId { get; set; }
    public long? JugadorEquipoId { get; set; }
    public long? JugadorRelacionadoId { get; set; }
    public string Tipo { get; set; } = string.Empty;
    public short? Minuto { get; set; }
    public string? Motivo { get; set; }
    public string? Observaciones { get; set; }
}

public sealed class SincronizarVocaliaRequestDto
{
    public Guid UuidSync { get; set; }
    public long PartidoId { get; set; }
    public long? VocaliaId { get; set; }
    public int? VersionEsperada { get; set; }
    public DateTime? InicioRealUtc { get; set; }
    public DateTime? FinRealUtc { get; set; }
    public string? ArbitroPrincipal { get; set; }
    public string? ArbitroLinea1 { get; set; }
    public string? ArbitroLinea2 { get; set; }
    public short? GolesLocalCancha { get; set; }
    public short? GolesVisitanteCancha { get; set; }
    public bool NoPresentoLocal { get; set; }
    public bool NoPresentoVisitante { get; set; }
    public string? InformeArbitro { get; set; }
    public string? InformeVocal { get; set; }
    public string? ObservacionesCapitanLocal { get; set; }
    public string? ObservacionesCapitanVisitante { get; set; }
    public string? IncidentesGenerales { get; set; }
    public List<AlineacionSincronizarDto> Alineaciones { get; set; } = new();
    public List<EventoSincronizarDto> Eventos { get; set; } = new();
}

public static class SincronizacionResultados
{
    public const string Sincronizada = "SINCRONIZADA";
    public const string YaSincronizada = "YA_SINCRONIZADA";
    public const string Conflicto = "CONFLICTO";
    public const string RechazadaValidacion = "RECHAZADA_VALIDACION";
}

public sealed record SincronizarVocaliaResponseDto(
    bool Sincronizada,
    string Resultado,
    long? VocaliaId,
    long PartidoId,
    Guid UuidSync,
    int? Version,
    string? EstadoVocalia,
    string? EstadoPartido,
    DateTime RecibidaEnUtc,
    IReadOnlyList<string> Advertencias,
    IReadOnlyList<string> Errores);

public enum SincronizacionOutcomeKind
{
    Created = 201,
    Ok = 200,
    BadRequest = 400,
    NotFound = 404,
    Conflict = 409
}

public sealed record SincronizacionExecutionResult(
    SincronizacionOutcomeKind Outcome,
    SincronizarVocaliaResponseDto Response);
