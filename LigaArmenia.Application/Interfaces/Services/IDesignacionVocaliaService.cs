using LigaArmenia.Application.DTOs.Common;
using LigaArmenia.Application.DTOs.Designaciones;
using LigaArmenia.Application.DTOs.Vocales;

namespace LigaArmenia.Application.Interfaces.Services;

public interface IDesignacionVocaliaService
{
    Task<DesignacionPagedResultDto> SearchPagedAsync(DesignacionFilterDto filter, CancellationToken cancellationToken = default);
    Task<DesignacionDetalleDto?> GetDetalleAsync(long partidoId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<CategoriaOpcionDto>> GetCategoriasAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<VocalDisponibleDto>> GetVocalesDisponiblesAsync(CancellationToken cancellationToken = default);
    Task<PropuestaDesignacionDto> ProponerAsync(long partidoId, CancellationToken cancellationToken = default);
    Task<OperationResult> DesignarAsync(GuardarDesignacionDto dto, CancellationToken cancellationToken = default);
    Task<OperationResult> SustituirAsync(GuardarDesignacionDto dto, CancellationToken cancellationToken = default);
    Task<OperationResult> DelegarDiaAsync(DateOnly fecha, string? cancha, CancellationToken cancellationToken = default);
}
