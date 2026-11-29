namespace LigaArmenia.Domain.Constants;

public static class SancionEstados
{
    public const string Preventiva = "PREVENTIVA";
    public const string Activa = "ACTIVA";
    public const string Cumplida = "CUMPLIDA";
    public const string Anulada = "ANULADA";

    public static IReadOnlyList<string> Valores { get; } = Array.AsReadOnly(new[]
    {
        Preventiva, Activa, Cumplida, Anulada
    });
}
