namespace LigaArmenia.Infrastructure.Security.Options;

public sealed class QrTokenOptions
{
    public const string SectionName = "QrToken";

    public string SecretKey { get; set; } = string.Empty;

    public bool IsValid =>
        !string.IsNullOrWhiteSpace(SecretKey) &&
        SecretKey.Length >= 32;
}
