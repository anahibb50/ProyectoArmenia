using LigaArmenia.Application.DTOs.Common;
using LigaArmenia.Application.DTOs.Competencia;

namespace LigaArmenia.Application.Interfaces.Repositories;

public interface ICompetenciaRepository
{
    Task<IReadOnlyList<CategoriaCompetencia>> CategoriasAsync(CancellationToken ct);
    Task<IReadOnlyList<EquipoCompetencia>> EquiposAsync(short categoriaId, CancellationToken ct);
    Task<IReadOnlyList<TurnoCompetencia>> TurnosAsync(CancellationToken ct);
    Task<IReadOnlyList<PartidoCompetencia>> PartidosAsync(short categoriaId, short etapa, bool publico, CancellationToken ct);
    Task<PartidoCompetencia?> PartidoAsync(long id, CancellationToken ct);
    Task<IReadOnlyList<CambioCompetencia>> HistorialAsync(long id, CancellationToken ct);
    Task<IReadOnlyList<PosicionCompetencia>> PosicionesAsync(short categoriaId, short etapa, CancellationToken ct);
    Task<IReadOnlyList<GoleadorCompetencia>> GoleadoresAsync(short categoriaId, CancellationToken ct);
    Task<IReadOnlyList<SancionImprimible>> SancionesAsync(string? estado, CancellationToken ct);
    Task<VocaliaImprimible?> VocaliaAsync(long partidoId, CancellationToken ct);
    Task<OperationResult> GenerarAsync(GenerarCalendario solicitud, long usuarioId, CancellationToken ct);
    Task<OperationResult> EditarAsync(EditarPartido solicitud, long usuarioId, CancellationToken ct);
}
