namespace LigaArmenia.Application.DTOs.Cargos;

public sealed record CargoDto(long Id, long PartidoId, string Equipo, string Tipo, string Concepto,
    decimal Monto, decimal Pagado, string Estado, long? ReunionId);
public sealed record PartidoCargoDto(long Id, DateOnly? Fecha, string Local, string Visitante, decimal Arbitraje);
public sealed record EquipoCargoDto(long Id, string Nombre);
public sealed record ActaCargoDto(long Id, string Tipo, string? Numero);
public sealed record EventoCargoDto(long Id, long EquipoId, string Tipo, short? Minuto);
public sealed record CargoTarifaDto(string Codigo, string Tipo, string Descripcion, decimal Monto);
public sealed record OpcionesCargoDto(PartidoCargoDto Partido, IReadOnlyList<EquipoCargoDto> Equipos,
    IReadOnlyList<EventoCargoDto> Eventos, IReadOnlyList<CargoTarifaDto> Tarifas);
public sealed record NuevoCargoDto(long PartidoId, long? EquipoId, string Tipo, string? Concepto,
    decimal? Monto, long? EventoId);


public sealed record PagoCargoDto(long Id, decimal Monto, DateTime PagadoEn, string? Referencia, long? CreadoPor);
public sealed record DetalleCargoDto(CargoDto Cargo, IReadOnlyList<PagoCargoDto> Pagos);
public sealed record NuevoPagoDto(long CargoId, decimal Monto, string Referencia);
