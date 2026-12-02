using LigaArmenia.Application.DTOs.Common;
using LigaArmenia.Application.DTOs.Designaciones;
using LigaArmenia.Application.DTOs.Vocales;
using LigaArmenia.Application.Interfaces.Persistence;
using LigaArmenia.Application.Interfaces.Repositories;
using LigaArmenia.Application.Interfaces.Security;
using LigaArmenia.Application.Interfaces.Services;
using LigaArmenia.Domain.Entities;

namespace LigaArmenia.Application.Services;

public sealed class DesignacionVocaliaService : IDesignacionVocaliaService
{
    private readonly IDesignacionVocaliaRepository _repository;
    private readonly IVocalService _vocalService;
    private readonly ITransactionRunner _transactionRunner;
    private readonly ICurrentUserService _currentUser;

    public DesignacionVocaliaService(
        IDesignacionVocaliaRepository repository,
        IVocalService vocalService,
        ITransactionRunner transactionRunner,
        ICurrentUserService currentUser)
    {
        _repository = repository;
        _vocalService = vocalService;
        _transactionRunner = transactionRunner;
        _currentUser = currentUser;
    }

    public async Task<DesignacionPagedResultDto> SearchPagedAsync(
        DesignacionFilterDto filter,
        CancellationToken cancellationToken = default)
    {
        var page = filter.Page < 1 ? 1 : filter.Page;
        var pageSize = Math.Clamp(filter.PageSize, 5, 50);
        filter.Page = page;
        filter.PageSize = pageSize;

        var (items, totalFiltered, totalSin, totalDes, totalSus) =
            await _repository.SearchPartidosAsync(filter, cancellationToken);

        var totalPages = Math.Max(1, (int)Math.Ceiling((double)totalFiltered / pageSize));
        return new DesignacionPagedResultDto
        {
            Items = items,
            Page = Math.Clamp(page, 1, totalPages),
            PageSize = pageSize,
            TotalFiltered = totalFiltered,
            TotalSinDesignar = totalSin,
            TotalDesignados = totalDes,
            TotalSustituidos = totalSus
        };
    }

    public Task<DesignacionDetalleDto?> GetDetalleAsync(long partidoId, CancellationToken cancellationToken = default)
        => _repository.GetDetalleAsync(partidoId, cancellationToken);

    public Task<IReadOnlyList<CategoriaOpcionDto>> GetCategoriasAsync(CancellationToken cancellationToken = default)
        => _repository.GetCategoriasAsync(cancellationToken);

    public Task<IReadOnlyList<VocalDisponibleDto>> GetVocalesDisponiblesAsync(CancellationToken cancellationToken = default)
        => _vocalService.GetAvailableForDesignationAsync(cancellationToken);

    public Task<OperationResult> DesignarAsync(GuardarDesignacionDto dto, CancellationToken cancellationToken = default)
        => GuardarAsync(dto, esSustitucion: false, cancellationToken);

    public Task<OperationResult> SustituirAsync(GuardarDesignacionDto dto, CancellationToken cancellationToken = default)
        => GuardarAsync(dto, esSustitucion: true, cancellationToken);

    private async Task<OperationResult> GuardarAsync(
        GuardarDesignacionDto dto,
        bool esSustitucion,
        CancellationToken cancellationToken)
    {
        if (dto.PartidoId <= 0)
            return OperationResult.Fail("Seleccione un partido válido.");

        if (dto.EquipoResponsableId <= 0)
            return OperationResult.Fail("Seleccione el equipo responsable de la vocalía.");

        if (dto.VocalId <= 0)
            return OperationResult.Fail("Seleccione un vocal activo.");

        var observaciones = NormalizeText(dto.Observaciones, 1000);
        var motivo = NormalizeText(dto.MotivoSustitucion, 500);

        return await _transactionRunner.ExecuteAsync(async ct =>
        {
            var partido = await _repository.GetPartidoForUpdateAsync(dto.PartidoId, ct);
            if (partido is null)
                return OperationResult.Fail("El partido seleccionado no existe.");

            var detalle = await _repository.GetDetalleAsync(dto.PartidoId, ct);
            if (detalle is null)
                return OperationResult.Fail("No se pudo cargar el detalle del partido.");

            if (!detalle.PuedeModificarse)
                return OperationResult.Fail(detalle.MotivoBloqueo ?? "Esta designación no puede modificarse.");

            if (dto.EquipoResponsableId != partido.EquipoLocalId &&
                dto.EquipoResponsableId != partido.EquipoVisitanteId)
            {
                return OperationResult.Fail(
                    "El equipo responsable debe ser el local o el visitante del partido.");
            }

            var vocal = await _repository.GetVocalActivoAsync(dto.VocalId, ct);
            if (vocal is null)
            {
                return OperationResult.Fail(
                    "El vocal seleccionado no existe, está inactivo o no tiene rol VOCAL vigente.");
            }

            var existing = partido.DesignacionesVocalium
                ?? await _repository.GetByPartidoIdAsync(partido.Id, ct);

            if (esSustitucion && existing is null)
            {
                return OperationResult.Fail(
                    "No existe una designación previa para sustituir. Registre primero la designación.");
            }

            if (!esSustitucion && existing is not null && existing.VocalId is not null)
            {
                return OperationResult.Fail(
                    "Este partido ya tiene un vocal designado. Use la opción de sustitución para cambiarlo.");
            }

            if (esSustitucion && string.IsNullOrWhiteSpace(motivo))
                return OperationResult.Fail("Indique el motivo de la sustitución del vocal.");

            var now = DateTime.UtcNow;
            var actorId = _currentUser.UserId;

            if (existing is null)
            {
                var nueva = new DesignacionesVocalium
                {
                    PartidoId = partido.Id,
                    EquipoResponsableId = dto.EquipoResponsableId,
                    VocalId = dto.VocalId,
                    Observaciones = observaciones,
                    DesignadoEn = now,
                    CreadoEn = now,
                    ActualizadoEn = now,
                    CreadoPor = actorId,
                    ActualizadoPor = actorId
                };
                await _repository.AddDesignacionAsync(nueva, ct);
                await _repository.SaveChangesAsync(ct);
                return OperationResult.Ok(
                    $"Designación registrada: {vocal.Nombres} atenderá el encuentro.");
            }

            var vocalAnteriorId = existing.VocalId;
            var equipoAnteriorId = existing.EquipoResponsableId;
            var cambioReal =
                vocalAnteriorId != dto.VocalId ||
                equipoAnteriorId != dto.EquipoResponsableId;

            if (esSustitucion && !cambioReal)
            {
                return OperationResult.Fail(
                    "Seleccione un vocal u equipo responsable diferente al actual para registrar la sustitución.");
            }

            if (esSustitucion || cambioReal)
            {
                await _repository.AddCambioAsync(new CambiosDesignacionVocal
                {
                    PartidoId = partido.Id,
                    EquipoAnteriorId = equipoAnteriorId,
                    EquipoNuevoId = dto.EquipoResponsableId,
                    VocalAnteriorId = vocalAnteriorId,
                    VocalNuevoId = dto.VocalId,
                    Motivo = motivo ?? (esSustitucion ? "Sustitución de vocal" : "Actualización de designación"),
                    CambiadoPor = actorId,
                    RegistradoEn = now,
                    CreadoEn = now,
                    ActualizadoEn = now,
                    CreadoPor = actorId,
                    ActualizadoPor = actorId
                }, ct);
            }

            existing.EquipoResponsableId = dto.EquipoResponsableId;
            existing.VocalId = dto.VocalId;
            existing.Observaciones = observaciones ?? existing.Observaciones;
            existing.DesignadoEn = now;
            existing.ActualizadoEn = now;
            existing.ActualizadoPor = actorId;

            await _repository.SaveChangesAsync(ct);

            return OperationResult.Ok(esSustitucion
                ? $"Sustitución registrada. Nuevo vocal designado: {vocal.Nombres}."
                : $"Designación actualizada: {vocal.Nombres}.");
        }, cancellationToken);
    }

    private static string? NormalizeText(string? value, int maxLength)
    {
        var trimmed = value?.Trim();
        if (string.IsNullOrWhiteSpace(trimmed))
            return null;
        return trimmed.Length <= maxLength ? trimmed : trimmed[..maxLength];
    }
}
