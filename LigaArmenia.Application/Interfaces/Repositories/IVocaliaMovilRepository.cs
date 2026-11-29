using LigaArmenia.Application.DTOs.Movil;

namespace LigaArmenia.Application.Interfaces.Repositories;

public interface IVocaliaMovilRepository
{
    Task<IReadOnlyList<PartidoAsignadoMovilDto>> ListAssignedMatchesAsync(
        long? vocalIdFilter,
        DateOnly? fecha,
        bool incluirCerrados,
        CancellationToken cancellationToken = default);

    Task<bool> MatchExistsAsync(long partidoId, CancellationToken cancellationToken = default);

    Task<PrecargaVocaliaResponseDto?> GetMatchPreloadAsync(
        long partidoId,
        CancellationToken cancellationToken = default);

    Task<SincronizacionExecutionResult> SyncVocaliaAsync(
        SincronizarVocaliaRequestDto request,
        long actorUsuarioId,
        CancellationToken cancellationToken = default);

    Task<bool> VocaliaExistsAsync(long vocaliaId, CancellationToken cancellationToken = default);

    Task<EstadoVocaliaResponseDto?> GetVocaliaStatusAsync(
        long vocaliaId,
        bool usuarioPuedeRegistrarCorreccion,
        CancellationToken cancellationToken = default);
}
