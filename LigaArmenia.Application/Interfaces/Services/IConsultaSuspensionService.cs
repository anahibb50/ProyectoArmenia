namespace LigaArmenia.Application.Interfaces.Services;

public interface IConsultaSuspensionService
{
    Task<bool> TieneSuspensionConfirmadaAsync(long jugadorId, DateTime? inicioUtc, CancellationToken ct);
}
