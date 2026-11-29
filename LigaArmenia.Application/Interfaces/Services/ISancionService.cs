using LigaArmenia.Application.DTOs.Sanciones;
using LigaArmenia.Application.DTOs.Common;

namespace LigaArmenia.Application.Interfaces.Services;

public interface ISancionService
{
    Task<SancionPageDto> SearchPagedAsync(string? busqueda, string? estado, int page,
        int pageSize, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<JugadorSancionDto>> SearchPlayersAsync(string? busqueda, long? seleccionado,
        CancellationToken cancellationToken = default);
    Task<OperationResult> RegisterPreventiveAsync(RegistroSancionDto dto, CancellationToken cancellationToken = default);
    Task<SancionDetalleDto?> GetDetailAsync(long id, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<ReunionDisciplinaDto>> GetMeetingsAsync(CancellationToken cancellationToken = default);
    Task<OperationResult> ResolvePreventiveAsync(ResolverSancionDto dto, CancellationToken cancellationToken = default);
}
