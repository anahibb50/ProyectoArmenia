using LigaArmenia.Application.DTOs.Common;
using LigaArmenia.Application.DTOs.Designaciones;
using LigaArmenia.Application.DTOs.Vocales;
using LigaArmenia.Application.Interfaces.Persistence;
using LigaArmenia.Application.Interfaces.Repositories;
using LigaArmenia.Application.Interfaces.Security;
using LigaArmenia.Application.Interfaces.Services;
using LigaArmenia.Domain.Entities;
using LigaArmenia.Domain.Rules;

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

    public async Task<PropuestaDesignacionDto> ProponerAsync(long partidoId, CancellationToken cancellationToken = default)
    {
        var detalle = await _repository.GetDetalleAsync(partidoId, cancellationToken);
        if (detalle is null)
            return new PropuestaDesignacionDto { Motivo = "El partido seleccionado no existe." };

        if (!detalle.PuedeModificarse)
            return new PropuestaDesignacionDto { Motivo = detalle.MotivoBloqueo ?? "Esta designación no puede modificarse." };

        if (detalle.Fecha is null)
            return new PropuestaDesignacionDto { Motivo = "El partido no tiene fecha, así que no se puede calcular el vocal." };

        var dia = await _repository.GetPartidosDelDiaAsync(detalle.Fecha.Value, null, cancellationToken);
        return await CompletarPropuestaAsync(partidoId, dia, cancellationToken);
    }

    public Task<OperationResult> DelegarDiaAsync(
        DateOnly fecha,
        string? cancha,
        CancellationToken cancellationToken = default)
    {
        return _transactionRunner.ExecuteAsync(async ct =>
        {
            var dia = await _repository.GetPartidosDelDiaAsync(fecha, cancha, ct);
            if (dia.Count == 0)
                return OperationResult.Fail("Ese día no tiene partidos para la cancha elegida.");

            var pendientes = dia.Where(p => !p.YaTieneVocal && p.PuedeModificarse).ToList();
            if (pendientes.Count == 0)
                return OperationResult.Fail("Los partidos de ese día ya tienen vocal o no se pueden modificar.");

            var asignaciones = ReglasVocaliaEquipo.Resolver(dia);
            var equipoIds = asignaciones.Select(a => a.EquipoResponsableId).Distinct().ToArray();
            var vocales = await _repository.GetVocalesActivosPorEquipoAsync(equipoIds, ct);
            var porEquipo = vocales
                .Where(v => v.EquipoId.HasValue)
                .GroupBy(v => v.EquipoId!.Value)
                .ToDictionary(g => g.Key, g => g.First());

            var hechas = 0;
            var avisos = new List<string>();
            var now = DateTime.UtcNow;
            var actorId = _currentUser.UserId;

            foreach (var partido in pendientes.OrderBy(p => p.Hora).ThenBy(p => p.PartidoId))
            {
                var asignacion = asignaciones.FirstOrDefault(a => a.PartidoId == partido.PartidoId);
                var titulo = $"{partido.Hora:HH:mm} {partido.EquipoLocalNombre} vs {partido.EquipoVisitanteNombre}";
                if (asignacion is null)
                {
                    avisos.Add($"{titulo}: hace falta otro partido del mismo grupo ese día.");
                    continue;
                }

                if (!porEquipo.TryGetValue(asignacion.EquipoResponsableId, out var vocal))
                {
                    avisos.Add($"{titulo}: {asignacion.EquipoResponsableNombre} no tiene un usuario de vocal.");
                    continue;
                }

                var tracked = await _repository.GetPartidoForUpdateAsync(partido.PartidoId, ct);
                if (tracked is null || tracked.DesignacionesVocalium?.VocalId is not null)
                    continue;

                if (tracked.DesignacionesVocalium is null)
                {
                    await _repository.AddDesignacionAsync(new DesignacionesVocalium
                    {
                        PartidoId = tracked.Id,
                        EquipoResponsableId = asignacion.EquipoResponsableId,
                        VocalId = vocal.Id,
                        DesignadoEn = now,
                        CreadoEn = now,
                        ActualizadoEn = now,
                        CreadoPor = actorId,
                        ActualizadoPor = actorId
                    }, ct);
                }
                else
                {
                    tracked.DesignacionesVocalium.EquipoResponsableId = asignacion.EquipoResponsableId;
                    tracked.DesignacionesVocalium.VocalId = vocal.Id;
                    tracked.DesignacionesVocalium.DesignadoEn = now;
                    tracked.DesignacionesVocalium.ActualizadoEn = now;
                    tracked.DesignacionesVocalium.ActualizadoPor = actorId;
                }

                hechas++;
            }

            if (hechas == 0)
                return OperationResult.Fail(string.Join(" ", avisos));

            await _repository.SaveChangesAsync(ct);
            var mensaje = $"Se delegaron {hechas} vocalía(s). El vocal es el usuario del equipo visitante del siguiente partido.";
            if (avisos.Count > 0)
                mensaje += " " + string.Join(" ", avisos);
            return OperationResult.Ok(mensaje);
        }, cancellationToken);
    }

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

            if (!esSustitucion)
            {
                if (partido.Fecha is null)
                    return OperationResult.Fail("El partido no tiene fecha, así que no se puede calcular el vocal.");

                var dia = await _repository.GetPartidosDelDiaAsync(partido.Fecha.Value, null, ct);
                var asignacion = ReglasVocaliaEquipo.Resolver(dia).FirstOrDefault(a => a.PartidoId == partido.Id);
                if (asignacion is null)
                {
                    return OperationResult.Fail(
                        "Ese día no hay otro partido del mismo grupo para tomar el vocal. Sénior A y Sénior B se cubren entre sí. Infantil solo con Infantil y Femenino solo con Femenino.");
                }

                if (dto.EquipoResponsableId != asignacion.EquipoResponsableId)
                {
                    return OperationResult.Fail(
                        $"La vocalía de este partido corresponde al visitante del siguiente encuentro ({asignacion.EquipoResponsableNombre}).");
                }

                if (vocal.EquipoId != asignacion.EquipoResponsableId)
                    return OperationResult.Fail($"El vocal debe ser el usuario de {asignacion.EquipoResponsableNombre}.");
            }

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

    private async Task<PropuestaDesignacionDto> CompletarPropuestaAsync(
        long partidoId,
        IReadOnlyList<PartidoVocaliaDia> dia,
        CancellationToken cancellationToken)
    {
        var asignacion = ReglasVocaliaEquipo.Resolver(dia).FirstOrDefault(a => a.PartidoId == partidoId);
        if (asignacion is null)
        {
            return new PropuestaDesignacionDto
            {
                Motivo = "Ese día no hay otro partido del mismo grupo para tomar el vocal. Sénior A y Sénior B se cubren entre sí. Infantil solo con Infantil y Femenino solo con Femenino."
            };
        }

        var vocales = await _repository.GetVocalesActivosPorEquipoAsync(
            new[] { asignacion.EquipoResponsableId },
            cancellationToken);
        var vocal = vocales.FirstOrDefault();
        if (vocal is null)
        {
            return new PropuestaDesignacionDto
            {
                Motivo = $"La vocalía le corresponde a {asignacion.EquipoResponsableNombre} ({asignacion.DescripcionSiguiente}) y ese equipo no tiene un usuario de vocal."
            };
        }

        return new PropuestaDesignacionDto
        {
            Puede = true,
            EquipoResponsableId = asignacion.EquipoResponsableId,
            EquipoResponsableNombre = asignacion.EquipoResponsableNombre,
            VocalId = vocal.Id,
            VocalNombre = vocal.Nombres,
            PartidoSiguiente = asignacion.DescripcionSiguiente
        };
    }

    private static string? NormalizeText(string? value, int maxLength)
    {
        var trimmed = value?.Trim();
        if (string.IsNullOrWhiteSpace(trimmed))
            return null;
        return trimmed.Length <= maxLength ? trimmed : trimmed[..maxLength];
    }
}
