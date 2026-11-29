using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using LigaArmenia.Application.Interfaces.Security;
using LigaArmenia.Infrastructure.Security.Options;
using Microsoft.Extensions.Options;

namespace LigaArmenia.Infrastructure.Security;

public sealed class HmacJugadorQrTokenService : IJugadorQrTokenService
{
    private const string TokenPrefix = "LDBLA-J1-";
    private const string PayloadPrefix = "ldbla:jugador:v1:";
    private const int TruncatedHashBytes = 16;

    private readonly QrTokenOptions _options;

    public HmacJugadorQrTokenService(IOptions<QrTokenOptions> options)
    {
        _options = options.Value;
    }

    public bool IsConfigured => _options.IsValid;

    public string GenerateToken(long jugadorId)
    {
        if (jugadorId <= 0)
            throw new ArgumentOutOfRangeException(nameof(jugadorId), "El identificador del jugador debe ser positivo.");

        if (!_options.IsValid)
        {
            throw new InvalidOperationException(
                "La clave secreta 'QrToken:SecretKey' no está configurada correctamente en User Secrets o variables de entorno (mínimo 32 caracteres).");
        }

        var keyBytes = Encoding.UTF8.GetBytes(_options.SecretKey);
        var payloadBytes = Encoding.UTF8.GetBytes(
            string.Concat(PayloadPrefix, jugadorId.ToString(CultureInfo.InvariantCulture)));

        var hash = HMACSHA256.HashData(keyBytes, payloadBytes);
        var base64Url = Convert.ToBase64String(hash, 0, TruncatedHashBytes)
            .Replace('+', '-')
            .Replace('/', '_')
            .TrimEnd('=');

        return string.Concat(TokenPrefix, base64Url);
    }
}
