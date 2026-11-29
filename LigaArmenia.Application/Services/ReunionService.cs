using LigaArmenia.Application.DTOs.Common;
using LigaArmenia.Application.DTOs.Reuniones;
using LigaArmenia.Application.Interfaces.Repositories;
using LigaArmenia.Application.Interfaces.Security;
using LigaArmenia.Application.Interfaces.Services;
using LigaArmenia.Domain.Constants;
using LigaArmenia.Domain.Entities;
using LigaArmenia.Domain.Rules;

namespace LigaArmenia.Application.Services;

public sealed class ReunionService(IReunionRepository repository, ICurrentUserService currentUser,
    IUserSecurityStateService security) : IReunionService
{
    private async Task<UserSecurityState?> StateAsync(CancellationToken ct) =>
        currentUser.IsAuthenticated && currentUser.UserId is long id
            ? await security.GetStateAsync(id, ct) : null;

    private static string[] Types(UserSecurityState? state)
    {
        var tipos = new List<string>();
        if (state?.HasPermission(SystemPermissions.VocaliasRevisar) == true) tipos.Add(ReunionReglas.Tecnica);
        if (state?.HasPermission(SystemPermissions.SancionesGestionar) == true) tipos.Add(ReunionReglas.Disciplina);
        return tipos.ToArray();
    }

    public async Task<ReunionPanelDto?> GetPanelAsync(CancellationToken ct)
    {
        var state = await StateAsync(ct);
        var tipos = Types(state);
        if (tipos.Length == 0) return null;
        return new ReunionPanelDto(tipos, await repository.ListAsync(tipos, ct),
            state?.HasPermission(SystemPermissions.VocaliasRevisar) == true);
    }

    public async Task<OperationResult> RegisterAsync(NuevaReunionDto dto, CancellationToken ct)
    {
        var tipos = Types(await StateAsync(ct));
        if (!tipos.Contains(dto.Tipo)) return OperationResult.Fail("No tiene permiso para este tipo de acta.");
        var numero = dto.NumeroActa?.Trim() ?? "";
        var notas = string.IsNullOrWhiteSpace(dto.Observaciones) ? null : dto.Observaciones.Trim();
        if (dto.Fecha == default || dto.Fecha > ReglasJugador.Hoy() || numero.Length > ReunionReglas.MaxNumeroActa
            || !ReunionReglas.TextoValido(numero) || (notas is not null &&
                (notas.Length > ReunionReglas.MaxTexto || !ReunionReglas.TextoValido(notas, multilinea: true))))
            return OperationResult.Fail("Revise la fecha, el número de acta y las observaciones.");
        var reunion = new Reunione { Fecha = dto.Fecha, Tipo = dto.Tipo, NumeroActa = numero, Observaciones = notas };
        return await repository.AddAsync(reunion, ct)
            ? OperationResult.Ok("Acta registrada correctamente.")
            : OperationResult.Fail("El número de acta ya existe.");
    }

    public async Task<IReadOnlyList<VocaliaRevisionDto>?> GetVocaliasAsync(string? estado, CancellationToken ct)
    {
        if ((await StateAsync(ct))?.HasPermission(SystemPermissions.VocaliasRevisar) != true) return null;
        return await repository.ListVocaliasAsync(estado, ct);
    }

    public async Task<VocaliaRevisionDetalleDto?> GetVocaliaAsync(long id, CancellationToken ct)
    {
        if ((await StateAsync(ct))?.HasPermission(SystemPermissions.VocaliasRevisar) != true) return null;
        return await repository.GetVocaliaAsync(id, ct);
    }

    private async Task<long?> ReviewerAsync(CancellationToken ct)
    {
        var state = await StateAsync(ct);
        return state?.HasPermission(SystemPermissions.VocaliasRevisar) == true ? currentUser.UserId : null;
    }

    public async Task<IReadOnlyList<RevisionHistorialDto>?> GetHistorialAsync(long id, CancellationToken ct)
        => await ReviewerAsync(ct) is not null ? await repository.GetHistorialAsync(id, ct) : null;

    public async Task<OperationResult> IniciarRevisionAsync(long id, int version, CancellationToken ct)
    {
        if (await ReviewerAsync(ct) is not long actorId) return OperationResult.Fail("No tiene permiso para revisar vocalías.");
        if (id <= 0 || version <= 0) return OperationResult.Fail("Vocalía no válida.");
        return await repository.IniciarRevisionAsync(id, version, actorId, DateTime.UtcNow, ct)
            ? OperationResult.Ok("Revisión iniciada.")
            : OperationResult.Fail("La vocalía o el partido cambió de estado. Actualice el informe.");
    }

    public async Task<OperationResult> ResolverVocaliaAsync(ResolverVocaliaDto dto, CancellationToken ct)
    {
        if (await ReviewerAsync(ct) is not long actorId) return OperationResult.Fail("No tiene permiso para resolver vocalías.");
        var fundamento = dto.Fundamento?.Trim() ?? "";
        if (dto.VocaliaId <= 0 || dto.Version <= 0 || dto.ReunionId <= 0 || fundamento.Length > ReunionReglas.MaxTexto || !ReunionReglas.TextoValido(fundamento, multilinea: true)
            || dto.Decision is not (ReunionReglas.Aprobada or ReunionReglas.Modificada or ReunionReglas.Observada))
            return OperationResult.Fail("Seleccione una decisión, un acta técnica y un fundamento válido.");
        if (dto.Decision == ReunionReglas.Modificada)
        {
            if (dto.TipoResultado is not (ReunionReglas.Reglamentario or ReunionReglas.NoPresentacion))
                return OperationResult.Fail("Seleccione el tipo de resolución. CANCHA corresponde a la aprobación ordinaria.");
            if (dto.TipoResultado == ReunionReglas.Reglamentario && (dto.GolesLocal is null or < 0 || dto.GolesVisitante is null or < 0))
                return OperationResult.Fail("Indique ambos goles oficiales y fundamente la modificación reglamentaria.");
            if (dto.TipoResultado == ReunionReglas.NoPresentacion && (dto.GolesLocal.HasValue || dto.GolesVisitante.HasValue))
                return OperationResult.Fail("Deje los goles oficiales vacíos: el resultado por no presentación se calcula en el servidor.");
        }
        else if (dto.GolesLocal.HasValue || dto.GolesVisitante.HasValue || !string.IsNullOrWhiteSpace(dto.TipoResultado))
            return OperationResult.Fail("Los goles oficiales y el tipo de resultado solo corresponden a una modificación.");
        return await repository.ResolverVocaliaAsync(dto with { Fundamento = fundamento }, actorId, DateTime.UtcNow, ct);
    }
}
