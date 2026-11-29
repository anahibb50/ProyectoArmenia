namespace LigaArmenia.Domain.Constants;

public static class ReunionReglas
{
    public const string Tecnica = "TECNICA";
    public const string Disciplina = "DISCIPLINA";
    public const string PendienteRevision = "PENDIENTE_REVISION";
    public const string EnRevision = "EN_REVISION";
    public const string Observada = "OBSERVADA";
    public const string Aprobada = "APROBADA";
    public const string Modificada = "MODIFICADA";
    public const string Reglamentario = "REGLAMENTARIO";
    public const string NoPresentacion = "NO_PRESENTACION";
    public const string Cancha = "CANCHA";
    public const int MaxNumeroActa = 50;
    public const int MaxTexto = 4000;

    public static bool EstadoRevisionValido(string? estado) =>
        estado is PendienteRevision or EnRevision or Observada or Aprobada;

    public static bool TextoValido(string texto, bool multilinea = false) =>
        !string.IsNullOrWhiteSpace(texto) && texto.Any(char.IsLetterOrDigit) &&
        !texto.Any(c => char.IsControl(c) && !(multilinea && c is ('\r' or '\n' or '\t')));
}
