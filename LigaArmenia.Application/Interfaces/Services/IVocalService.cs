using LigaArmenia.Application.DTOs.Common;
using LigaArmenia.Application.DTOs.Vocales;

namespace LigaArmenia.Application.Interfaces.Services;

public interface IVocalService
{
    Task<VocalPagedResultDto> SearchPagedAsync(VocalFilterDto filter, CancellationToken cancellationToken = default);
    Task<VocalDetailDto?> GetByIdAsync(long id, CancellationToken cancellationToken = default);
    Task<OperationResult> UpdateAsync(UpdateVocalDto dto, CancellationToken cancellationToken = default);
    Task<OperationResult> SetActiveStatusAsync(long vocalId, bool activo, CancellationToken cancellationToken = default);

    /// <summary>
    /// Retorna los vocales disponibles para futuras designaciones de partidos
    /// (perfil de vocal activo + usuario activo + rol VOCAL asignado).
    /// </summary>
    Task<IReadOnlyList<VocalDisponibleDto>> GetAvailableForDesignationAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Usuarios activos con rol VOCAL que aún no tienen perfil en ldbla.vocales.
    /// </summary>
    Task<IReadOnlyList<UsuarioElegibleVocalDto>> GetUsuariosElegiblesParaPerfilAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<EquipoOpcionVocalDto>> GetEquiposParaVocalAsync(long? equipoActualId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Crea el perfil de vocal a partir de un usuario existente con rol VOCAL
    /// y lo deja como el vocal de un equipo.
    /// </summary>
    Task<OperationResult> CreateFromUsuarioAsync(long usuarioId, long equipoId, string? telefono, CancellationToken cancellationToken = default);
}
