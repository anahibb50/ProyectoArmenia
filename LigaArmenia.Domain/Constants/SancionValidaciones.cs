namespace LigaArmenia.Domain.Constants;

public static class SancionValidaciones
{
    public const int MaxMotivo = 350;
    public const int MaxArticulo = 40;
    public const int MaxObservaciones = 2000;
    public const int MaxBusqueda = 180;

    public static bool TieneContenido(string? valor) =>
        !string.IsNullOrWhiteSpace(valor) && valor.Any(char.IsLetterOrDigit);

    public static bool TieneControlesInvalidos(string? valor, bool multilinea = false) =>
        valor?.Any(c => char.IsControl(c) && !(multilinea && c is ('\r' or '\n' or '\t'))) == true;
}
