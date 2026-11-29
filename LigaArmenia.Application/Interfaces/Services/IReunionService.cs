using LigaArmenia.Application.DTOs.Common;
using LigaArmenia.Application.DTOs.Reuniones;

namespace LigaArmenia.Application.Interfaces.Services;

public interface IReunionService
{
    Task<ReunionPanelDto?> GetPanelAsync(CancellationToken ct);
    Task<OperationResult> RegisterAsync(NuevaReunionDto dto, CancellationToken ct);
    Task<IReadOnlyList<VocaliaRevisionDto>?> GetVocaliasAsync(string? estado, CancellationToken ct);
    Task<VocaliaRevisionDetalleDto?> GetVocaliaAsync(long id, CancellationToken ct);
    Task<OperationResult> IniciarRevisionAsync(long id, int version, CancellationToken ct);
    Task<OperationResult> ResolverVocaliaAsync(ResolverVocaliaDto dto, CancellationToken ct);
    Task<IReadOnlyList<RevisionHistorialDto>?> GetHistorialAsync(long id, CancellationToken ct);
}
