using LigaArmenia.Application.DTOs.Common;
using LigaArmenia.Application.DTOs.Vocales;
using LigaArmenia.Application.Interfaces.Persistence;
using LigaArmenia.Application.Interfaces.Repositories;
using LigaArmenia.Application.Interfaces.Security;
using LigaArmenia.Application.Interfaces.Services;
using LigaArmenia.Domain.Constants;
using LigaArmenia.Domain.Entities;

namespace LigaArmenia.Application.Services;

public sealed class VocalService : IVocalService
{
    private readonly IVocalRepository _vocalRepository;
    private readonly ITransactionRunner _transactionRunner;
    private readonly ICurrentUserService _currentUser;
    private readonly IUserSecurityStateService _securityStateService;

    public VocalService(
        IVocalRepository vocalRepository,
        ITransactionRunner transactionRunner,
        ICurrentUserService currentUser,
        IUserSecurityStateService securityStateService)
    {
        _vocalRepository = vocalRepository;
        _transactionRunner = transactionRunner;
        _currentUser = currentUser;
        _securityStateService = securityStateService;
    }

    public async Task<VocalPagedResultDto> SearchPagedAsync(VocalFilterDto filter, CancellationToken cancellationToken = default)
    {
        var page = filter.Page < 1 ? 1 : filter.Page;
        var pageSize = Math.Clamp(filter.PageSize, 5, 50);

        var (items, totalFiltered, totalRegistrados, totalActivos, totalInactivos) =
            await _vocalRepository.SearchPagedAsync(filter.Busqueda, filter.Activo, page, pageSize, cancellationToken);

        var mapped = items.Select(v => new VocalListItemDto
        {
            Id = v.Id,
            UsuarioId = v.UsuarioId,
            Nombres = v.Nombres,
            Correo = v.Usuario?.Correo,
            Telefono = v.Telefono,
            EquipoId = v.EquipoId,
            EquipoEtiqueta = EtiquetaEquipo(v.Equipo),
            Activo = v.Activo,
            UsuarioActivo = v.Usuario?.Activo == true,
            TieneRolVocal = v.Usuario?.UsuariosRoleUsuarios.Any(ur =>
                string.Equals(ur.Rol.Nombre, SystemRoles.Vocal, StringComparison.OrdinalIgnoreCase)) == true,
            CreadoEn = v.CreadoEn,
            ActualizadoEn = v.ActualizadoEn
        }).ToList();

        var totalPages = Math.Max(1, (int)Math.Ceiling((double)totalFiltered / pageSize));
        var safePage = Math.Clamp(page, 1, totalPages);

        return new VocalPagedResultDto
        {
            Items = mapped,
            Page = safePage,
            PageSize = pageSize,
            TotalFiltered = totalFiltered,
            TotalRegistrados = totalRegistrados,
            TotalActivos = totalActivos,
            TotalInactivos = totalInactivos
        };
    }

    public async Task<VocalDetailDto?> GetByIdAsync(long id, CancellationToken cancellationToken = default)
    {
        var vocal = await _vocalRepository.GetByIdWithUserAsync(id, cancellationToken);
        if (vocal is null)
            return null;

        return new VocalDetailDto
        {
            Id = vocal.Id,
            UsuarioId = vocal.UsuarioId,
            Nombres = vocal.Nombres,
            Correo = vocal.Usuario?.Correo,
            Telefono = vocal.Telefono,
            EquipoId = vocal.EquipoId,
            EquipoEtiqueta = EtiquetaEquipo(vocal.Equipo),
            Activo = vocal.Activo,
            UsuarioActivo = vocal.Usuario?.Activo == true,
            TieneRolVocal = vocal.Usuario?.UsuariosRoleUsuarios.Any(ur =>
                string.Equals(ur.Rol.Nombre, SystemRoles.Vocal, StringComparison.OrdinalIgnoreCase)) == true,
            CreadoEn = vocal.CreadoEn,
            ActualizadoEn = vocal.ActualizadoEn
        };
    }

    public async Task<OperationResult> UpdateAsync(UpdateVocalDto dto, CancellationToken cancellationToken = default)
    {
        var nombres = dto.Nombres?.Trim() ?? string.Empty;
        var telefono = NormalizePhone(dto.Telefono);

        if (string.IsNullOrWhiteSpace(nombres))
            return OperationResult.Fail("Los nombres completos son obligatorios.");

        if (nombres.Length > 180)
            return OperationResult.Fail("Los nombres no pueden superar los 180 caracteres.");

        if (telefono is not null && telefono.Length > 35)
            return OperationResult.Fail("El teléfono no puede superar los 35 caracteres.");

        if (dto.EquipoId <= 0)
            return OperationResult.Fail("Seleccione el equipo de este vocal.");

        return await _transactionRunner.ExecuteAsync(async ct =>
        {
            var vocal = await _vocalRepository.GetByIdWithUserAsync(dto.Id, ct);
            if (vocal is null)
                return OperationResult.Fail("El perfil de vocal solicitado no existe.");

            var equipo = await ValidarEquipoLibreAsync(dto.EquipoId, vocal.Id, ct);
            if (!equipo.Succeeded)
                return equipo;

            var now = DateTime.UtcNow;
            var actorId = _currentUser.UserId;

            vocal.Nombres = nombres;
            vocal.EquipoId = dto.EquipoId;
            vocal.Telefono = telefono;
            vocal.ActualizadoEn = now;
            vocal.ActualizadoPor = actorId;

            if (vocal.Usuario is not null)
            {
                vocal.Usuario.Nombres = nombres;
                vocal.Usuario.ActualizadoEn = now;
                vocal.Usuario.ActualizadoPor = actorId;
            }

            await _vocalRepository.SaveChangesAsync(ct);

            if (vocal.UsuarioId.HasValue)
                _securityStateService.InvalidateUser(vocal.UsuarioId.Value);

            return OperationResult.Ok("Información del vocal actualizada correctamente.");
        }, cancellationToken);
    }

    public async Task<OperationResult> SetActiveStatusAsync(long vocalId, bool activo, CancellationToken cancellationToken = default)
    {
        return await _transactionRunner.ExecuteAsync(async ct =>
        {
            var vocal = await _vocalRepository.GetByIdWithUserAsync(vocalId, ct);
            if (vocal is null)
                return OperationResult.Fail("El perfil de vocal solicitado no existe.");

            if (!activo)
            {
                if (!vocal.Activo)
                    return OperationResult.Ok("El vocal ya se encuentra inactivo.");

                var pendingMatches = await _vocalRepository.CountPendingAssignedMatchesAsync(vocal.Id, ct);
                if (pendingMatches > 0)
                {
                    return OperationResult.Fail(
                        $"No se puede desactivar al vocal porque tiene {pendingMatches} partido(s) pendiente(s) asignado(s). " +
                        "Reasigna primero esos partidos antes de desactivarlo.");
                }
            }
            else
            {
                if (vocal.Usuario is null)
                {
                    return OperationResult.Fail(
                        "No se puede activar este perfil de vocal porque no tiene una cuenta de usuario asociada.");
                }

                if (!vocal.Usuario.Activo)
                {
                    return OperationResult.Fail(
                        "No se puede activar el vocal porque su cuenta de usuario asociada se encuentra inactiva. " +
                        "Activa primero la cuenta desde el módulo de Usuarios.");
                }

                var hasVocalRole = vocal.Usuario.UsuariosRoleUsuarios.Any(ur =>
                    string.Equals(ur.Rol.Nombre, SystemRoles.Vocal, StringComparison.OrdinalIgnoreCase));

                if (!hasVocalRole)
                {
                    return OperationResult.Fail(
                        "No se puede activar el vocal porque su usuario ya no tiene asignado el rol VOCAL.");
                }
            }

            vocal.Activo = activo;
            vocal.ActualizadoEn = DateTime.UtcNow;
            vocal.ActualizadoPor = _currentUser.UserId;

            await _vocalRepository.SaveChangesAsync(ct);

            if (vocal.UsuarioId.HasValue)
                _securityStateService.InvalidateUser(vocal.UsuarioId.Value);

            return OperationResult.Ok(activo
                ? "El perfil de vocal ha sido activado correctamente."
                : "El perfil de vocal ha sido desactivado. Su cuenta de usuario y otros roles se mantienen sin cambios.");
        }, cancellationToken);
    }

    public Task<IReadOnlyList<VocalDisponibleDto>> GetAvailableForDesignationAsync(CancellationToken cancellationToken = default)
    {
        return _vocalRepository.GetAvailableForDesignationAsync(cancellationToken);
    }

    public Task<IReadOnlyList<UsuarioElegibleVocalDto>> GetUsuariosElegiblesParaPerfilAsync(
        CancellationToken cancellationToken = default)
        => _vocalRepository.GetUsuariosElegiblesParaPerfilAsync(cancellationToken);

    public Task<IReadOnlyList<EquipoOpcionVocalDto>> GetEquiposParaVocalAsync(
        long? equipoActualId,
        CancellationToken cancellationToken = default)
        => _vocalRepository.GetEquiposParaVocalAsync(equipoActualId, cancellationToken);

    public async Task<OperationResult> CreateFromUsuarioAsync(
        long usuarioId,
        long equipoId,
        string? telefono,
        CancellationToken cancellationToken = default)
    {
        var phone = NormalizePhone(telefono);
        if (phone is not null && phone.Length > 35)
            return OperationResult.Fail("El teléfono no puede superar los 35 caracteres.");

        if (equipoId <= 0)
            return OperationResult.Fail("Seleccione el equipo de este vocal.");

        return await _transactionRunner.ExecuteAsync(async ct =>
        {
            var existing = await _vocalRepository.GetByUsuarioIdAsync(usuarioId, ct);
            if (existing is not null)
                return OperationResult.Fail("Este usuario ya tiene un perfil de vocal registrado.");

            var usuario = await _vocalRepository.GetUsuarioConRolVocalAsync(usuarioId, ct);
            if (usuario is null)
            {
                return OperationResult.Fail(
                    "El usuario no existe, está inactivo o no tiene el rol VOCAL asignado.");
            }

            var equipo = await ValidarEquipoLibreAsync(equipoId, vocalActualId: null, ct);
            if (!equipo.Succeeded)
                return equipo;

            var now = DateTime.UtcNow;
            var actorId = _currentUser.UserId;
            await _vocalRepository.AddAsync(new Vocale
            {
                UsuarioId = usuario.Id,
                EquipoId = equipoId,
                Nombres = usuario.Nombres,
                Telefono = phone,
                Activo = true,
                CreadoEn = now,
                ActualizadoEn = now,
                CreadoPor = actorId,
                ActualizadoPor = actorId
            }, ct);

            await _vocalRepository.SaveChangesAsync(ct);
            _securityStateService.InvalidateUser(usuario.Id);

            return OperationResult.Ok($"Perfil de vocal creado para {usuario.Nombres}.");
        }, cancellationToken);
    }

    private async Task<OperationResult> ValidarEquipoLibreAsync(
        long equipoId,
        long? vocalActualId,
        CancellationToken cancellationToken)
    {
        var equipo = await _vocalRepository.GetEquipoActivoAsync(equipoId, cancellationToken);
        if (equipo is null)
            return OperationResult.Fail("El equipo seleccionado no existe o está inactivo.");

        var ocupado = await _vocalRepository.GetByEquipoIdAsync(equipoId, cancellationToken);
        if (ocupado is not null && ocupado.Id != vocalActualId)
            return OperationResult.Fail($"El equipo {equipo.Nombre} ya tiene un vocal: {ocupado.Nombres}.");

        return OperationResult.Ok();
    }

    private static string EtiquetaEquipo(Equipo? equipo)
    {
        if (equipo is null)
            return "Sin equipo";

        var categoria = equipo.Categoria?.Nombre;
        var temporada = equipo.Temporada?.Nombre;
        if (string.IsNullOrWhiteSpace(categoria))
            return equipo.Nombre;

        return $"{equipo.Nombre} · {categoria} · {temporada}";
    }

    private static string? NormalizePhone(string? phone)
    {
        var trimmed = phone?.Trim();
        return string.IsNullOrWhiteSpace(trimmed) ? null : trimmed;
    }
}
