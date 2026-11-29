using LigaArmenia.Application.DTOs.Common;
using LigaArmenia.Application.DTOs.Sanciones;
using LigaArmenia.Domain.Entities;

namespace LigaArmenia.Application.Interfaces.Repositories;

public interface ISancionRepository
{
    Task<SancionPageDto> SearchPagedAsync(string? busqueda, string? estado, int page,
        int pageSize, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<JugadorSancionDto>> SearchPlayersAsync(string? busqueda, long? seleccionado,
        CancellationToken cancellationToken = default);
    Task<OperationResult> AddPreventiveAsync(SancionesJugador sancion, CancellationToken cancellationToken = default);
    Task<SancionDetalleDto?> GetDetailAsync(long id, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<ReunionDisciplinaDto>> GetMeetingsAsync(CancellationToken cancellationToken = default);
}
