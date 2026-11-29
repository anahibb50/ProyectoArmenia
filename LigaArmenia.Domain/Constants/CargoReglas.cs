namespace LigaArmenia.Domain.Constants;

public static class CargoReglas
{
    public const string Arbitraje = "ARBITRAJE";
    public const string Amarilla = "AMARILLA";
    public const string Multa = "MULTA";
    public const string Otro = "OTRO";
    public const string Propuesto = "PROPUESTO";
    public const string Confirmado = "CONFIRMADO";
    public const string Anulado = "ANULADO";
    public const string Tecnica = ReunionReglas.Tecnica;
    public const string Disciplina = ReunionReglas.Disciplina;
    public const decimal Centavo = 0.01m;
    public const decimal MinimoArbitraje = 2 * Centavo;
    public const decimal MaximoMonto = 99999999.99m;
    public const int MaximoConcepto = 200;
    public const int MaximoReferencia = 120;
    public const int MaximoFundamento = 350;

    public static bool ReferenciaValida(string referencia) =>
        referencia.Length is > 0 and <= MaximoReferencia &&
        referencia.Any(char.IsLetterOrDigit) &&
        referencia.All(c => char.IsLetterOrDigit(c) || c is ' ' or '-' or '_' or '/' or '.' or ':' or '#');

    public static bool FundamentoValido(string fundamento) =>
        fundamento.Length is > 0 and <= MaximoFundamento && ReunionReglas.TextoValido(fundamento);

    public static bool MontoValido(decimal monto) =>
        monto >= Centavo && monto <= MaximoMonto && decimal.Round(monto, 2) == monto;

    public static bool TipoTarifaValido(string tipo) => tipo is Amarilla or Multa or Otro;
}
