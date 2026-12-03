using MotorCredito.Dominio.Erros;
using MotorCredito.Dominio.Propostas;
using MotorCredito.Dominio.Tempo;

namespace MotorCredito.Infraestrutura.Mongo.Documentos;

internal static class MapeadorProposta
{
    public static PropostaDocumento ParaDocumento(Proposta proposta)
    {
        ArgumentNullException.ThrowIfNull(proposta);
        return new PropostaDocumento
        {
            IdProposta = proposta.IdProposta,
            DocumentoCpf = proposta.DocumentoCpf,
            ValorSolicitado = proposta.ValorSolicitado,
            RendaMensal = proposta.RendaMensal,
            Status = TextosEnum.Status(proposta.Status),
            CriadoEm = ParaUtc(proposta.CriadoEm),
            PontuacaoScore = proposta.PontuacaoScore,
            FaixaRisco = proposta.FaixaRisco is null ? null : TextosEnum.Faixa(proposta.FaixaRisco.Value),
            LimiteAprovado = proposta.LimiteAprovado,
            AvaliadoEm = proposta.AvaliadoEm is null ? null : ParaUtc(proposta.AvaliadoEm.Value),
            PublicadoEm = proposta.PublicadoEm is null ? null : ParaUtc(proposta.PublicadoEm.Value)
        };
    }

    public static Proposta ParaEntidade(PropostaDocumento documento)
    {
        ArgumentNullException.ThrowIfNull(documento);
        return new Proposta
        {
            IdProposta = documento.IdProposta,
            DocumentoCpf = documento.DocumentoCpf,
            ValorSolicitado = documento.ValorSolicitado,
            RendaMensal = documento.RendaMensal,
            Status = TextosEnum.Status(documento.Status, documento.IdProposta),
            CriadoEm = ParaOffset(documento.CriadoEm),
            PontuacaoScore = documento.PontuacaoScore,
            FaixaRisco = documento.FaixaRisco is null ? null : TextosEnum.Faixa(documento.FaixaRisco, documento.IdProposta),
            LimiteAprovado = documento.LimiteAprovado,
            AvaliadoEm = documento.AvaliadoEm is null ? null : ParaOffset(documento.AvaliadoEm.Value),
            PublicadoEm = documento.PublicadoEm is null ? null : ParaOffset(documento.PublicadoEm.Value)
        };
    }

    private static DateTime ParaUtc(DateTimeOffset data)
    {
        DatasUtc.ExigirUtc(data, nameof(data));
        return data.UtcDateTime;
    }

    private static DateTimeOffset ParaOffset(DateTime data)
    {
        return new DateTimeOffset(DateTime.SpecifyKind(data, DateTimeKind.Utc));
    }
}
