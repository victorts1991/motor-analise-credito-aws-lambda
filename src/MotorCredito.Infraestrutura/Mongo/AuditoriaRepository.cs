using MongoDB.Driver;
using MotorCredito.Dominio.Auditoria;
using MotorCredito.Dominio.Tempo;
using MotorCredito.Infraestrutura.Mongo.Documentos;

namespace MotorCredito.Infraestrutura.Mongo;

public sealed class AuditoriaRepository : IAuditoriaRepository
{
    private readonly IMongoCollection<RegistroAuditoriaDocumento> _colecao;

    public AuditoriaRepository(IMongoCollection<RegistroAuditoriaDocumento> colecao)
    {
        _colecao = colecao ?? throw new ArgumentNullException(nameof(colecao));
    }

    public static AuditoriaRepository Criar(IMongoDatabase banco, ConfiguracaoMongo configuracao)
    {
        ArgumentNullException.ThrowIfNull(banco);
        ArgumentNullException.ThrowIfNull(configuracao);
        return new AuditoriaRepository(banco.GetCollection<RegistroAuditoriaDocumento>(configuracao.ColecaoAuditoria));
    }

    public async Task<ResultadoRegistroAuditoria> RegistrarAsync(
        RegistroAuditoria registro,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(registro);
        DatasUtc.ExigirUtc(registro.AvaliadoEm, nameof(registro.AvaliadoEm));
        DatasUtc.ExigirUtc(registro.RegistradoEm, nameof(registro.RegistradoEm));

        var documento = MapeadorAuditoria.ParaDocumento(registro);
        try
        {
            await _colecao.InsertOneAsync(documento, cancellationToken: cancellationToken);
            return ResultadoRegistroAuditoria.Registrado;
        }
        catch (MongoWriteException excecao) when (
            excecao.WriteError.Category == ServerErrorCategory.DuplicateKey)
        {
            return ResultadoRegistroAuditoria.JaExistia;
        }
    }

    public async Task<IReadOnlyList<RegistroAuditoria>> ListarPorPropostaAsync(
        string idProposta,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrEmpty(idProposta);
        var filtro = Builders<RegistroAuditoriaDocumento>.Filter.Eq(item => item.IdProposta, idProposta);
        var documentos = await _colecao.Find(filtro)
            .SortBy(item => item.RegistradoEm)
            .ToListAsync(cancellationToken);
        return documentos.Select(MapeadorAuditoria.ParaEntidade).ToArray();
    }
}
