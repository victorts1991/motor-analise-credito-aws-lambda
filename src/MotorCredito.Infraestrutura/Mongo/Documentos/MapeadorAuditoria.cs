using MotorCredito.Dominio.Auditoria;

namespace MotorCredito.Infraestrutura.Mongo.Documentos;

internal static class MapeadorAuditoria
{
    public static RegistroAuditoriaDocumento ParaDocumento(RegistroAuditoria registro)
    {
        ArgumentNullException.ThrowIfNull(registro);
        return new RegistroAuditoriaDocumento
        {
            IdProposta = registro.IdProposta,
            Evento = TextosEnum.Evento(registro.Evento),
            Decisao = TextosEnum.Decisao(registro.Decisao),
            PontuacaoScore = registro.PontuacaoScore,
            FaixaRisco = TextosEnum.Faixa(registro.FaixaRisco),
            LimiteAprovado = registro.LimiteAprovado,
            AvaliadoEm = registro.AvaliadoEm.UtcDateTime,
            RegistradoEm = registro.RegistradoEm.UtcDateTime
        };
    }

    public static RegistroAuditoria ParaEntidade(RegistroAuditoriaDocumento documento)
    {
        ArgumentNullException.ThrowIfNull(documento);
        return new RegistroAuditoria
        {
            IdProposta = documento.IdProposta,
            Evento = TextosEnum.Evento(documento.Evento, documento.IdProposta),
            Decisao = TextosEnum.Decisao(documento.Decisao, documento.IdProposta),
            PontuacaoScore = documento.PontuacaoScore,
            FaixaRisco = TextosEnum.Faixa(documento.FaixaRisco, documento.IdProposta),
            LimiteAprovado = documento.LimiteAprovado,
            AvaliadoEm = new DateTimeOffset(DateTime.SpecifyKind(documento.AvaliadoEm, DateTimeKind.Utc)),
            RegistradoEm = new DateTimeOffset(DateTime.SpecifyKind(documento.RegistradoEm, DateTimeKind.Utc))
        };
    }
}
