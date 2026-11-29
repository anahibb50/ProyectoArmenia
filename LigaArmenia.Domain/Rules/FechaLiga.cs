namespace LigaArmenia.Domain.Rules;

public static class FechaLiga
{
    public static DateOnly DesdeUtc(DateTime utc)
    {
        if (TimeZoneInfo.TryFindSystemTimeZoneById("America/Guayaquil", out var zona)
            || TimeZoneInfo.TryFindSystemTimeZoneById("SA Pacific Standard Time", out zona))
            return DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(utc, zona));
        throw new InvalidOperationException("No se encontró la zona horaria de la liga.");
    }
}
