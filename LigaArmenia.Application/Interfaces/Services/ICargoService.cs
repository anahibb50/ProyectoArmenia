using LigaArmenia.Application.DTOs.Cargos;
using LigaArmenia.Application.DTOs.Common;

namespace LigaArmenia.Application.Interfaces.Services;

public interface ICargoService
{
    Task<IReadOnlyList<CargoDto>?> ListAsync(long? partidoId, string? estado, int pagina, CancellationToken ct);
    Task<IReadOnlyList<PartidoCargoDto>?> PartidosAsync(CancellationToken ct);
    Task<OpcionesCargoDto?> OpcionesAsync(long partidoId, CancellationToken ct);
    Task<IReadOnlyList<ActaCargoDto>?> ActasAsync(CancellationToken ct);
    Task<OperationResult> ConfigurarArbitrajeAsync(long partidoId, decimal costo, CancellationToken ct);
    Task<OperationResult> ProponerAsync(NuevoCargoDto dto, CancellationToken ct);
    Task<DetalleCargoDto?> DetalleAsync(long id, CancellationToken ct);
    Task<OperationResult> PagarAsync(NuevoPagoDto dto, CancellationToken ct);
    Task<OperationResult> ResolverAsync(long id, bool confirmar, long? reunionId, string? fundamento, CancellationToken ct);
}
