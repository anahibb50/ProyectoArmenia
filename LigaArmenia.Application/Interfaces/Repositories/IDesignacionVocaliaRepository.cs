using LigaArmenia.Application.DTOs.Designaciones;
using LigaArmenia.Domain.Entities;

namespace LigaArmenia.Application.Interfaces.Repositories;

public interface IDesignacionVocaliaRepository
{
    Task<(IReadOnlyList<DesignacionPartidoListItemDto> Items, int TotalFiltered, int TotalSinDesignar, int TotalDesignados, int TotalSustituidos)>
        SearchPartidosAsync(DesignacionFilterDto filter, CancellationToken cancellationToken = default);

    Task<DesignacionDetalleDto?> GetDetalleAsync(long partidoId, CancellationToken cancellationToken = default);

    Task<Partido?> GetPartidoForUpdateAsync(long partidoId, CancellationToken cancellationToken = default);

    Task<DesignacionesVocalium?> GetByPartidoIdAsync(long partidoId, CancellationToken cancellationToken = default);

    Task<Vocale?> GetVocalActivoAsync(long vocalId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<CategoriaOpcionDto>> GetCategoriasAsync(CancellationToken cancellationToken = default);

    Task AddDesignacionAsync(DesignacionesVocalium designacion, CancellationToken cancellationToken = default);

    Task AddCambioAsync(CambiosDesignacionVocal cambio, CancellationToken cancellationToken = default);

    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}
