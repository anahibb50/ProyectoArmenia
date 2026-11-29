using LigaArmenia.Application.DTOs.Common;
using LigaArmenia.Application.DTOs.Reuniones;
using LigaArmenia.Domain.Entities;

namespace LigaArmenia.Application.Interfaces.Repositories;

public interface IReunionRepository
{
    Task<IReadOnlyList<ReunionItemDto>> ListAsync(string[] tipos, CancellationToken ct);
    Task<bool> AddAsync(Reunione reunion, CancellationToken ct);
    Task<IReadOnlyList<VocaliaRevisionDto>> ListVocaliasAsync(string? estado, CancellationToken ct);
    Task<VocaliaRevisionDetalleDto?> GetVocaliaAsync(long id, CancellationToken ct);
    Task<bool> IniciarRevisionAsync(long id, int version, long actorId, DateTime now, CancellationToken ct);
    Task<OperationResult> ResolverVocaliaAsync(ResolverVocaliaDto dto, long actorId, DateTime now, CancellationToken ct);
    Task<IReadOnlyList<RevisionHistorialDto>> GetHistorialAsync(long id, CancellationToken ct);
}
