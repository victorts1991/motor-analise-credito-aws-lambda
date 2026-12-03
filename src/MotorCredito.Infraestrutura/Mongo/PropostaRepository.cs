using MongoDB.Driver;
using MotorCredito.Dominio.Eventos;
using MotorCredito.Dominio.Propostas;
using MotorCredito.Dominio.Score;
using MotorCredito.Dominio.Tempo;
using MotorCredito.Infraestrutura.Mongo.Documentos;

namespace MotorCredito.Infraestrutura.Mongo;

public sealed class PropostaRepository : IPropostaRepository
{
    private readonly IMongoCollection<PropostaDocumento> _colecao;

    public PropostaRepository(IMongoCollection<PropostaDocumento> colecao)
    {
        _colecao = colecao ?? throw new ArgumentNullException(nameof(colecao));
    }

    public static PropostaRepository Criar(IMongoDatabase banco, ConfiguracaoMongo configuracao)
    {
        ArgumentNullException.ThrowIfNull(banco);
        ArgumentNullException.ThrowIfNull(configuracao);
        return new PropostaRepository(banco.GetCollection<PropostaDocumento>(configuracao.ColecaoPropostas));
    }

    public async Task<Proposta> RegistrarRecebimentoAsync(
        PropostaRecebidaEvent evento,
        DateTimeOffset criadoEm,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(evento);
        DatasUtc.ExigirUtc(criadoEm, nameof(criadoEm));
        criadoEm = DatasUtc.TruncarParaMilissegundos(criadoEm);

        var documento = new PropostaDocumento
        {
            IdProposta = evento.IdProposta,
            DocumentoCpf = evento.DocumentoCpf,
            ValorSolicitado = evento.ValorSolicitado,
            RendaMensal = evento.RendaMensal,
            Status = "EM_PROCESSAMENTO",
            CriadoEm = criadoEm.UtcDateTime
        };

        var filtro = Builders<PropostaDocumento>.Filter.Eq(item => item.IdProposta, evento.IdProposta);
        var atualizacao = Builders<PropostaDocumento>.Update
            .SetOnInsert(item => item.IdProposta, documento.IdProposta)
            .SetOnInsert(item => item.DocumentoCpf, documento.DocumentoCpf)
            .SetOnInsert(item => item.ValorSolicitado, documento.ValorSolicitado)
            .SetOnInsert(item => item.RendaMensal, documento.RendaMensal)
            .SetOnInsert(item => item.Status, documento.Status)
            .SetOnInsert(item => item.CriadoEm, documento.CriadoEm);

        var opcoes = new FindOneAndUpdateOptions<PropostaDocumento>
        {
            IsUpsert = true,
            ReturnDocument = ReturnDocument.After
        };

        try
        {
            var existente = await _colecao.FindOneAndUpdateAsync(filtro, atualizacao, opcoes, cancellationToken);
            return MapeadorProposta.ParaEntidade(existente);
        }
        catch (MongoWriteException excecao) when (IsDuplicata(excecao))
        {
            return await TentarDevolverExistenteAsync(filtro, atualizacao, opcoes, cancellationToken);
        }
        catch (MongoCommandException excecao) when (IsDuplicata(excecao))
        {
            return await TentarDevolverExistenteAsync(filtro, atualizacao, opcoes, cancellationToken);
        }
    }

    public async Task<Proposta?> RegistrarDecisaoAsync(
        AvaliacaoScoreResponse resposta,
        DateTimeOffset avaliadoEm,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(resposta);
        DatasUtc.ExigirUtc(avaliadoEm, nameof(avaliadoEm));
        avaliadoEm = DatasUtc.TruncarParaMilissegundos(avaliadoEm);

        var filtro = Builders<PropostaDocumento>.Filter.And(
            Builders<PropostaDocumento>.Filter.Eq(item => item.IdProposta, resposta.IdProposta),
            Builders<PropostaDocumento>.Filter.Eq(item => item.Status, "EM_PROCESSAMENTO"));
        var atualizacao = Builders<PropostaDocumento>.Update
            .Set(item => item.Status, TextosEnum.Status(TransicoesProposta.StatusDaDecisao(resposta.Decisao)))
            .Set(item => item.PontuacaoScore, resposta.PontuacaoScore)
            .Set(item => item.FaixaRisco, TextosEnum.Faixa(resposta.FaixaRisco))
            .Set(item => item.LimiteAprovado, resposta.LimiteAprovado)
            .Set(item => item.AvaliadoEm, avaliadoEm.UtcDateTime);
        var opcoes = new FindOneAndUpdateOptions<PropostaDocumento> { ReturnDocument = ReturnDocument.After };

        var documento = await _colecao.FindOneAndUpdateAsync(filtro, atualizacao, opcoes, cancellationToken);
        return documento is null ? null : MapeadorProposta.ParaEntidade(documento);
    }

    public async Task<bool> MarcarPublicadaAsync(
        string idProposta,
        DateTimeOffset publicadoEm,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrEmpty(idProposta);
        DatasUtc.ExigirUtc(publicadoEm, nameof(publicadoEm));
        publicadoEm = DatasUtc.TruncarParaMilissegundos(publicadoEm);

        var filtro = Builders<PropostaDocumento>.Filter.And(
            Builders<PropostaDocumento>.Filter.Eq(item => item.IdProposta, idProposta),
            Builders<PropostaDocumento>.Filter.In(item => item.Status, new[] { "APROVADA", "REPROVADA" }),
            Builders<PropostaDocumento>.Filter.Exists(item => item.PublicadoEm, false));
        var atualizacao = Builders<PropostaDocumento>.Update.Set(item => item.PublicadoEm, publicadoEm.UtcDateTime);

        var resultado = await _colecao.UpdateOneAsync(filtro, atualizacao, cancellationToken: cancellationToken);
        return resultado.ModifiedCount == 1;
    }

    public async Task<Proposta?> ObterAsync(string idProposta, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrEmpty(idProposta);
        var filtro = Builders<PropostaDocumento>.Filter.Eq(item => item.IdProposta, idProposta);
        var documento = await _colecao.Find(filtro).FirstOrDefaultAsync(cancellationToken);
        return documento is null ? null : MapeadorProposta.ParaEntidade(documento);
    }

    private async Task<Proposta> TentarDevolverExistenteAsync(
        FilterDefinition<PropostaDocumento> filtro,
        UpdateDefinition<PropostaDocumento> atualizacao,
        FindOneAndUpdateOptions<PropostaDocumento> opcoes,
        CancellationToken cancellationToken)
    {
        var existente = await _colecao.FindOneAndUpdateAsync(filtro, atualizacao, opcoes, cancellationToken);
        return MapeadorProposta.ParaEntidade(existente);
    }

    private static bool IsDuplicata(MongoWriteException excecao)
    {
        return excecao.WriteError.Category == ServerErrorCategory.DuplicateKey
            || excecao.WriteError.Code == 11000;
    }

    private static bool IsDuplicata(MongoCommandException excecao)
    {
        return excecao.Code == 11000;
    }
}
