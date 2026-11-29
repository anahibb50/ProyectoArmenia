namespace LigaArmenia.Application.Interfaces.Security;

/// <summary>
/// Genera tokens QR opacos y deterministas para identificar jugadores offline
/// sin exponer cédulas, nombres, fechas de nacimiento ni identificadores internos.
/// </summary>
public interface IJugadorQrTokenService
{
    bool IsConfigured { get; }

    string GenerateToken(long jugadorId);
}
