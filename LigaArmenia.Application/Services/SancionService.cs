using LigaArmenia.Application.DTOs.Sanciones;
using LigaArmenia.Application.Interfaces.Repositories;
using LigaArmenia.Application.Interfaces.Services;
using LigaArmenia.Domain.Constants;
using LigaArmenia.Domain.Entities;
using LigaArmenia.Application.DTOs.Common;
using LigaArmenia.Application.Interfaces.Security;

namespace LigaArmenia.Application.Services;

public sealed class SancionService(ISancionRepository repository, ICurrentUserService currentUser,
    IUserSecurityStateService securityStateService) : ISancionService
{
    public Task<SancionPageDto> SearchPagedAsync(string? busqueda, string? estado, int page,
        int pageSize, CancellationToken cancellationToken = default)
    {
        var term = string.IsNullOrWhiteSpace(busqueda) ? null : busqueda.Trim();
        if (term is { Length: > SancionValidaciones.MaxBusqueda } || SancionValidaciones.TieneControlesInvalidos(term))
            term = null;

        var estadoNormalizado = SancionEstados.Valores.FirstOrDefault(value =>
            string.Equals(value, estado?.Trim(), StringComparison.OrdinalIgnoreCase));

        return repository.SearchPagedAsync(term, estadoNormalizado, Math.Max(1, page),
            Math.Clamp(pageSize, 5, 50), cancellationToken);
    }
    public Task<IReadOnlyList<JugadorSancionDto>> SearchPlayersAsync(string? busqueda, long? seleccionado,
        CancellationToken cancellationToken = default)
    {
        var term = string.IsNullOrWhiteSpace(busqueda) ? null : busqueda.Trim();
        if (term is { Length: > SancionValidaciones.MaxBusqueda } || SancionValidaciones.TieneControlesInvalidos(term))
            term = null;
        return repository.SearchPlayersAsync(term, seleccionado, cancellationToken);
    }

    public async Task<OperationResult> RegisterPreventiveAsync(RegistroSancionDto dto,
        CancellationToken cancellationToken = default)
    {
        if (!currentUser.IsAuthenticated || currentUser.UserId is not long actorId)
            return OperationResult.Fail("No se pudo identificar al usuario responsable.");

        var state = await securityStateService.GetStateAsync(actorId, cancellationToken);
        if (state?.HasPermission(SystemPermissions.SancionesGestionar) != true)
            return OperationResult.Fail("No tiene permiso para registrar sanciones.");

        var motivo = dto.Motivo?.Trim() ?? string.Empty;
        var articulo = string.IsNullOrWhiteSpace(dto.Articulo) ? null : dto.Articulo.Trim();
        var observaciones = string.IsNullOrWhiteSpace(dto.Observaciones) ? null : dto.Observaciones.Trim();

        if (dto.JugadorId <= 0)
            return OperationResult.Fail("Seleccione un jugador válido.");
        if (!SancionValidaciones.TieneContenido(motivo) || motivo.Length > SancionValidaciones.MaxMotivo
            || SancionValidaciones.TieneControlesInvalidos(motivo, multilinea: true))
            return OperationResult.Fail("Ingrese un motivo válido, sin caracteres de control.");
        if (articulo is { Length: > SancionValidaciones.MaxArticulo }
            || SancionValidaciones.TieneControlesInvalidos(articulo))
            return OperationResult.Fail("Revise el artículo del reglamento.");
        if (dto.PartidosImpuestos < 0)
            return OperationResult.Fail("Los partidos propuestos no pueden ser negativos.");
        if (observaciones is { Length: > SancionValidaciones.MaxObservaciones }
            || SancionValidaciones.TieneControlesInvalidos(observaciones, multilinea: true))
            return OperationResult.Fail("Revise la longitud y los caracteres de las observaciones.");

        var now = DateTime.UtcNow;
        var sancion = new SancionesJugador
        {
            JugadorId = dto.JugadorId,
            Motivo = motivo,
            Articulo = articulo,
            PartidosImpuestos = dto.PartidosImpuestos,
            Observaciones = observaciones,
            Estado = SancionEstados.Preventiva,
            CreadoEn = now,
            ActualizadoEn = now,
            CreadoPor = actorId,
            ActualizadoPor = actorId
        };

        return await repository.AddPreventiveAsync(sancion, cancellationToken);
    }

    public Task<SancionDetalleDto?> GetDetailAsync(long id, CancellationToken cancellationToken = default)
        => repository.GetDetailAsync(id, cancellationToken);

    public Task<IReadOnlyList<ReunionDisciplinaDto>> GetMeetingsAsync(CancellationToken cancellationToken = default)
        => repository.GetMeetingsAsync(cancellationToken);

    public async Task<OperationResult> ResolvePreventiveAsync(ResolverSancionDto dto,
        CancellationToken cancellationToken = default)
    {
        if (!currentUser.IsAuthenticated || currentUser.UserId is not long actorId)
            return OperationResult.Fail("No se pudo identificar al responsable.");

        var state = await securityStateService.GetStateAsync(actorId, cancellationToken);
        if (state?.HasPermission(SystemPermissions.SancionesGestionar) != true)
            return OperationResult.Fail("No tiene permiso para resolver sanciones.");

        var fundamento = dto.Fundamento?.Trim() ?? string.Empty;
        var confirma = dto.Decision == SancionEstados.Activa;
        var anula = dto.Decision == SancionEstados.Anulada;
        if (dto.SancionId <= 0 || dto.ReunionId <= 0 || (!confirma && !anula)
            || !SancionValidaciones.TieneContenido(fundamento)
            || fundamento.Length > SancionValidaciones.MaxObservaciones
            || SancionValidaciones.TieneControlesInvalidos(fundamento, multilinea: true)
            || (confirma && (dto.PartidosImpuestos is null or <= 0))
            || (anula && dto.PartidosImpuestos is < 0))
            return OperationResult.Fail("Revise la decisión, el acta, el fundamento y los partidos impuestos.");

        return OperationResult.Fail("Resolución definitiva no habilitada: se requiere verificar las dos firmas de la Comisión de Disciplina (Art. 91).");
    }
}
