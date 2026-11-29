namespace LigaArmenia.Application.DTOs.Sanciones;

public sealed record JugadorSancionDto(long Id, string Nombres);

public sealed record RegistroSancionDto(long JugadorId, string Motivo, string? Articulo,
    short PartidosImpuestos, string? Observaciones);
