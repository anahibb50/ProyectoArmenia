using LigaArmenia.Application.DTOs.Cargos;
using LigaArmenia.Application.DTOs.Common;
using LigaArmenia.Application.Interfaces.Repositories;
using LigaArmenia.Application.Interfaces.Security;
using LigaArmenia.Application.Interfaces.Services;
using LigaArmenia.Domain.Constants;

namespace LigaArmenia.Application.Services;

public sealed class CargoService(ICargoRepository repository, ICurrentUserService currentUser,
    IUserSecurityStateService security) : ICargoService
{
    private async Task<long?> ActorAsync(CancellationToken ct)
    {
        if (!currentUser.IsAuthenticated || currentUser.UserId is not long id) return null;
        var state = await security.GetStateAsync(id, ct);
        return state is { Activo: true, IsAdmin: true } ? id : null;
    }

    public async Task<IReadOnlyList<CargoDto>?> ListAsync(long? partidoId, string? estado, int pagina, CancellationToken ct)
        => await ActorAsync(ct) is not null ? await repository.ListAsync(partidoId, estado, Math.Clamp(pagina, 1, 10000), ct) : null;
    public async Task<IReadOnlyList<PartidoCargoDto>?> PartidosAsync(CancellationToken ct)
        => await ActorAsync(ct) is not null ? await repository.PartidosAsync(ct) : null;
    public async Task<OpcionesCargoDto?> OpcionesAsync(long partidoId, CancellationToken ct)
        => await ActorAsync(ct) is not null ? await repository.OpcionesAsync(partidoId, ct) : null;
    public async Task<IReadOnlyList<ActaCargoDto>?> ActasAsync(CancellationToken ct)
        => await ActorAsync(ct) is not null ? await repository.ActasAsync(ct) : null;

    public async Task<OperationResult> ConfigurarArbitrajeAsync(long partidoId, decimal costo, CancellationToken ct)
    {
        if (await ActorAsync(ct) is not long actor) return OperationResult.Fail("No autorizado.");
        if (partidoId <= 0 || costo < CargoReglas.MinimoArbitraje || !CargoReglas.MontoValido(costo))
            return OperationResult.Fail("Ingrese un costo de al menos dos centavos, con hasta dos decimales.");
        return await repository.ConfigurarArbitrajeAsync(partidoId, costo, actor, ct);
    }

    public async Task<OperationResult> ProponerAsync(NuevoCargoDto dto, CancellationToken ct)
    {
        if (await ActorAsync(ct) is not long actor) return OperationResult.Fail("No autorizado.");
        if (dto.PartidoId <= 0 || (dto.Tipo != CargoReglas.Arbitraje && !CargoReglas.TipoTarifaValido(dto.Tipo)))
            return OperationResult.Fail("Seleccione un partido y tipo de cargo válido.");
        if (dto.Tipo == CargoReglas.Arbitraje)
            return await repository.ProponerAsync(dto with { EquipoId = null, EventoId = null, Monto = null, Concepto = "Arbitraje del partido" }, actor, ct);
        var concepto = dto.Concepto?.Trim() ?? "";
        if (dto.EquipoId is null or <= 0 || concepto.Length is 0 or > CargoReglas.MaximoConcepto || concepto.Any(char.IsControl) ||
            dto.EventoId is <= 0 || (dto.Tipo == CargoReglas.Amarilla && dto.EventoId is null) ||
            (dto.Monto is decimal monto && !CargoReglas.MontoValido(monto)))
            return OperationResult.Fail("Seleccione equipo, tarifa y evento válido cuando corresponda.");
        return await repository.ProponerAsync(dto with { Concepto = concepto.ToUpperInvariant() }, actor, ct);
    }

    public async Task<DetalleCargoDto?> DetalleAsync(long id, CancellationToken ct)
        => id > 0 && await ActorAsync(ct) is not null ? await repository.DetalleAsync(id, ct) : null;

    public async Task<OperationResult> PagarAsync(NuevoPagoDto dto, CancellationToken ct)
    {
        if (await ActorAsync(ct) is not long actor) return OperationResult.Fail("No autorizado.");
        var referencia = dto.Referencia?.Trim() ?? "";
        if (dto.CargoId <= 0 || !CargoReglas.MontoValido(dto.Monto) || !CargoReglas.ReferenciaValida(referencia) || referencia.ToUpperInvariant().Length > CargoReglas.MaximoReferencia)
            return OperationResult.Fail("Ingrese un monto positivo con hasta dos decimales y una referencia válida.");
        return await repository.PagarAsync(dto with { Referencia = referencia.ToUpperInvariant() }, actor, ct);
    }

    public async Task<OperationResult> ResolverAsync(long id, bool confirmar, long? reunionId, string? fundamento, CancellationToken ct)
    {
        if (await ActorAsync(ct) is not long actor) return OperationResult.Fail("No autorizado.");
        if (id <= 0 || reunionId is null or <= 0)
            return OperationResult.Fail("Seleccione un cargo y el acta que respalda la decisión.");
        fundamento = fundamento?.Trim() ?? "";
        if (!confirmar && !CargoReglas.FundamentoValido(fundamento))
            return OperationResult.Fail("Ingrese el fundamento de anulación registrado en el acta.");
        return await repository.ResolverAsync(id, confirmar, reunionId, confirmar ? null : fundamento, actor, ct);
    }
}
