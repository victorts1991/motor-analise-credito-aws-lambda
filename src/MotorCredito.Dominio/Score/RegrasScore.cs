namespace MotorCredito.Dominio.Score;

public static class RegrasScore
{
    public const int PrazoReferenciaMeses = 24;
    public const decimal MultiplicadorCapacidade = 4.8m;
    public const int ScoreMinimoBaixo = 700;
    public const int ScoreMinimoMedio = 500;

    private static readonly (decimal Multiplicador, int Pontuacao)[] Faixas =
    [
        (2.4m, 900),
        (4.8m, 750),
        (7.2m, 600),
        (9.6m, 450),
        (12m, 300)
    ];

    internal static IReadOnlyList<(decimal Multiplicador, int Pontuacao)> ObterFaixas()
    {
        return Faixas;
    }
}
