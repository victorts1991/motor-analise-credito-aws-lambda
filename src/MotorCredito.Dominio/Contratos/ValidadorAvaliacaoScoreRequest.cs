using MotorCredito.Dominio.Score;

namespace MotorCredito.Dominio.Contratos;

public static class ValidadorAvaliacaoScoreRequest
{
    public static IReadOnlyList<ErroValidacao> Validar(AvaliacaoScoreRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var erros = new List<ErroValidacao>();
        if (!RegrasDeCampo.IdPropostaValido(request.IdProposta))
        {
            erros.Add(new ErroValidacao("idProposta", "formato inválido"));
        }

        if (request.ValorSolicitado <= 0)
        {
            erros.Add(new ErroValidacao("valorSolicitado", "deve ser maior que zero"));
        }
        else if (!RegrasDeCampo.ValorMonetarioTemNoMaximoDuasCasas(request.ValorSolicitado))
        {
            erros.Add(new ErroValidacao("valorSolicitado", "deve ter no máximo duas casas decimais"));
        }

        if (request.RendaMensal <= 0)
        {
            erros.Add(new ErroValidacao("rendaMensal", "deve ser maior que zero"));
        }
        else if (!RegrasDeCampo.ValorMonetarioTemNoMaximoDuasCasas(request.RendaMensal))
        {
            erros.Add(new ErroValidacao("rendaMensal", "deve ter no máximo duas casas decimais"));
        }

        return erros;
    }
}
