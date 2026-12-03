using MotorCredito.Dominio.Auditoria;
using MotorCredito.Dominio.Erros;
using MotorCredito.Dominio.Propostas;

namespace MotorCredito.Infraestrutura.Mongo.Documentos;

internal static class TextosEnum
{
    public static string Status(StatusProposta valor) => valor switch
    {
        StatusProposta.EmProcessamento => "EM_PROCESSAMENTO",
        StatusProposta.Aprovada => "APROVADA",
        StatusProposta.Reprovada => "REPROVADA",
        _ => throw new PropostaInconsistenteException(string.Empty, "status com valor desconhecido")
    };

    public static StatusProposta Status(string texto, string idProposta)
    {
        return texto switch
        {
            "EM_PROCESSAMENTO" => StatusProposta.EmProcessamento,
            "APROVADA" => StatusProposta.Aprovada,
            "REPROVADA" => StatusProposta.Reprovada,
            _ => throw new PropostaInconsistenteException(idProposta, "status com valor desconhecido")
        };
    }

    public static string Decisao(DecisaoCredito valor) => valor switch
    {
        DecisaoCredito.Aprovada => "APROVADA",
        DecisaoCredito.Reprovada => "REPROVADA",
        _ => throw new ArgumentOutOfRangeException(nameof(valor))
    };

    public static DecisaoCredito Decisao(string texto, string idProposta)
    {
        return texto switch
        {
            "APROVADA" => DecisaoCredito.Aprovada,
            "REPROVADA" => DecisaoCredito.Reprovada,
            _ => throw new PropostaInconsistenteException(idProposta, "decisao com valor desconhecido")
        };
    }

    public static string Faixa(FaixaRisco valor) => valor switch
    {
        FaixaRisco.Baixo => "BAIXO",
        FaixaRisco.Medio => "MEDIO",
        FaixaRisco.Alto => "ALTO",
        _ => throw new ArgumentOutOfRangeException(nameof(valor))
    };

    public static FaixaRisco Faixa(string texto, string idProposta)
    {
        return texto switch
        {
            "BAIXO" => FaixaRisco.Baixo,
            "MEDIO" => FaixaRisco.Medio,
            "ALTO" => FaixaRisco.Alto,
            _ => throw new PropostaInconsistenteException(idProposta, "faixaRisco com valor desconhecido")
        };
    }

    public static string Evento(TipoEventoAuditoria valor) => valor switch
    {
        TipoEventoAuditoria.DecisaoRegistrada => "DECISAO_REGISTRADA",
        _ => throw new ArgumentOutOfRangeException(nameof(valor))
    };

    public static TipoEventoAuditoria Evento(string texto, string idProposta)
    {
        return texto switch
        {
            "DECISAO_REGISTRADA" => TipoEventoAuditoria.DecisaoRegistrada,
            _ => throw new PropostaInconsistenteException(idProposta, "evento com valor desconhecido")
        };
    }
}
