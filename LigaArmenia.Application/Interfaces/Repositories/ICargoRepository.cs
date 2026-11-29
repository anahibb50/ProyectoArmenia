using LigaArmenia.Application.DTOs.Cargos;
using LigaArmenia.Application.DTOs.Common;

namespace LigaArmenia.Application.Interfaces.Repositories;

public interface ICargoRepository
{
    Task<IReadOnlyList<CargoDto>> ListAsync(long? partidoId, string? estado, int pagina, CancellationToken ct);
    Task<IReadOnlyList<PartidoCargoDto>> PartidosAsync(CancellationToken ct);
    Task<OpcionesCargoDto?> OpcionesAsync(long partidoId, CancellationToken ct);
    Task<IReadOnlyList<ActaCargoDto>> ActasAsync(CancellationToken ct);
    Task<OperationResult> ConfigurarArbitrajeAsync(long partidoId, decimal costo, long actor, CancellationToken ct);
    Task<OperationResult> ProponerAsync(NuevoCargoDto dto, long actor, CancellationToken ct);
    Task<DetalleCargoDto?> DetalleAsync(long id, CancellationToken ct);
    Task<OperationResult> PagarAsync(NuevoPagoDto dto, long actor, CancellationToken ct);
    Task<OperationResult> ResolverAsync(long id, bool confirmar, long? reunionId, string? fundamento, long actor, CancellationToken ct);
}
