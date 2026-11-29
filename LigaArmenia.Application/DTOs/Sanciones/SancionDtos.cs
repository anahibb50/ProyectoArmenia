namespace LigaArmenia.Application.DTOs.Sanciones;

public sealed record SancionItemDto(long Id, string Jugador, string Motivo, string? Articulo,
    string Estado, short PartidosImpuestos, int PartidosCumplidos)
{
    public int? PartidosPendientes => Estado == LigaArmenia.Domain.Constants.SancionEstados.Activa
        ? Math.Max(0, PartidosImpuestos - PartidosCumplidos)
        : null;
}

public sealed record SancionPageDto(IReadOnlyList<SancionItemDto> Items, string? Busqueda,
    string? Estado, int Page, int PageSize, int TotalFiltered, int TotalPages);

public sealed record SancionDetalleDto(long Id, string Jugador, string Motivo, string? Articulo,
    string Estado, short PartidosImpuestos, int PartidosCumplidos, string? Observaciones,
    DateTime CreadoEn, DateTime? ResueltaEn, long? VocaliaOrigenId, long? ReunionId,
    long? CreadoPor, long? ActualizadoPor)
{
    public bool PuedeResolver => Estado == LigaArmenia.Domain.Constants.SancionEstados.Preventiva
        && PartidosCumplidos == 0 && ResueltaEn is null;
}

public sealed record ReunionDisciplinaDto(long Id, DateOnly Fecha, string? NumeroActa);

public sealed record ResolverSancionDto(long SancionId, long ReunionId, string Decision,
    short? PartidosImpuestos, string Fundamento);
