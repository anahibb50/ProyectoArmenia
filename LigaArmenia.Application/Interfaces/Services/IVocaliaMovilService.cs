using LigaArmenia.Application.DTOs.Common;
using LigaArmenia.Application.DTOs.Movil;

namespace LigaArmenia.Application.Interfaces.Services;

public interface IVocaliaMovilService
{
    Task<OperationResult<PartidosAsignadosResponseDto>> GetAssignedMatchesAsync(
        long usuarioId,
        DateOnly? fecha = null,
        bool incluirCerrados = false,
        CancellationToken cancellationToken = default);

    Task<bool> MatchExistsAsync(
        long partidoId,
        CancellationToken cancellationToken = default);

    Task<OperationResult<PrecargaVocaliaResponseDto>> GetMatchPreloadAsync(
        long partidoId,
        CancellationToken cancellationToken = default);

    Task<SincronizacionExecutionResult> SyncVocaliaAsync(
        SincronizarVocaliaRequestDto request,
        long actorUsuarioId,
        CancellationToken cancellationToken = default);

    Task<bool> VocaliaExistsAsync(
        long vocaliaId,
        CancellationToken cancellationToken = default);

    Task<OperationResult<EstadoVocaliaResponseDto>> GetVocaliaStatusAsync(
        long vocaliaId,
        long usuarioId,
        CancellationToken cancellationToken = default);
}
