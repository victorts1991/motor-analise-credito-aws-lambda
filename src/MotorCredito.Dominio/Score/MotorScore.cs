using MotorCredito.Dominio.Contratos;
using MotorCredito.Dominio.Erros;
using MotorCredito.Dominio.Propostas;

namespace MotorCredito.Dominio.Score;

public static class MotorScore
{
    public static AvaliacaoScoreResponse Avaliar(AvaliacaoScoreRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var erros = ValidadorAvaliacaoScoreRequest.Validar(request);
        if (erros.Count != 0)
        {
            throw new EntradaScoreInvalidaException(erros);
        }

        var pontuacaoScore = 150;
        foreach (var faixa in RegrasScore.ObterFaixas())
        {
            if (request.ValorSolicitado / faixa.Multiplicador <= request.RendaMensal)
            {
                pontuacaoScore = faixa.Pontuacao;
                break;
            }
        }

        var faixaRisco = pontuacaoScore >= RegrasScore.ScoreMinimoBaixo
            ? FaixaRisco.Baixo
            : pontuacaoScore >= RegrasScore.ScoreMinimoMedio
                ? FaixaRisco.Medio
                : FaixaRisco.Alto;

        var decisao = faixaRisco == FaixaRisco.Alto
            ? DecisaoCredito.Reprovada
            : DecisaoCredito.Aprovada;

        var limiteAprovado = 0m;
        if (decisao == DecisaoCredito.Aprovada)
        {
            if (request.ValorSolicitado / RegrasScore.MultiplicadorCapacidade <= request.RendaMensal)
            {
                limiteAprovado = request.ValorSolicitado;
            }
            else
            {
                limiteAprovado = decimal.Round(
                    request.RendaMensal * RegrasScore.MultiplicadorCapacidade,
                    2,
                    MidpointRounding.ToZero);
            }
        }

        return new AvaliacaoScoreResponse(
            request.IdProposta,
            decisao,
            pontuacaoScore,
            faixaRisco,
            limiteAprovado);
    }
}
