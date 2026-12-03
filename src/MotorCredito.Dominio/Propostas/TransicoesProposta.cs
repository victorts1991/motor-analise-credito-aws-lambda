using MotorCredito.Dominio.Erros;

namespace MotorCredito.Dominio.Propostas;

public static class TransicoesProposta
{
    public static StatusProposta StatusDaDecisao(DecisaoCredito decisao)
    {
        return decisao switch
        {
            DecisaoCredito.Aprovada => StatusProposta.Aprovada,
            DecisaoCredito.Reprovada => StatusProposta.Reprovada,
            _ => throw new ArgumentOutOfRangeException(nameof(decisao))
        };
    }

    public static void VerificarConsistencia(Proposta proposta)
    {
        ArgumentNullException.ThrowIfNull(proposta);

        if (!Enum.IsDefined(proposta.Status))
            throw Inconsistente(proposta, "status com valor desconhecido");

        if (proposta.Status == StatusProposta.EmProcessamento)
        {
            if (proposta.PontuacaoScore is not null)
                throw Inconsistente(proposta, "pontuacaoScore deve ser nulo em EM_PROCESSAMENTO");
            if (proposta.FaixaRisco is not null)
                throw Inconsistente(proposta, "faixaRisco deve ser nulo em EM_PROCESSAMENTO");
            if (proposta.LimiteAprovado is not null)
                throw Inconsistente(proposta, "limiteAprovado deve ser nulo em EM_PROCESSAMENTO");
            if (proposta.AvaliadoEm is not null)
                throw Inconsistente(proposta, "avaliadoEm deve ser nulo em EM_PROCESSAMENTO");
            if (proposta.PublicadoEm is not null)
                throw Inconsistente(proposta, "publicadoEm deve ser nulo em EM_PROCESSAMENTO");
            return;
        }

        if (proposta.PontuacaoScore is null)
            throw Inconsistente(proposta, "pontuacaoScore deve ser preenchido");
        if (proposta.FaixaRisco is null)
            throw Inconsistente(proposta, "faixaRisco deve ser preenchido");
        if (proposta.LimiteAprovado is null)
            throw Inconsistente(proposta, "limiteAprovado deve ser preenchido");
        if (proposta.AvaliadoEm is null)
            throw Inconsistente(proposta, "avaliadoEm deve ser preenchido");

        if (proposta.Status == StatusProposta.Aprovada && proposta.LimiteAprovado <= 0)
            throw Inconsistente(proposta, "limiteAprovado deve ser maior que zero quando APROVADA");
        if (proposta.Status == StatusProposta.Reprovada && proposta.LimiteAprovado != 0)
            throw Inconsistente(proposta, "limiteAprovado deve ser zero quando REPROVADA");
    }

    private static PropostaInconsistenteException Inconsistente(Proposta proposta, string invariante)
    {
        return new PropostaInconsistenteException(proposta.IdProposta, invariante);
    }
}
