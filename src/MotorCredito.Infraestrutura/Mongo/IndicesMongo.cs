using MongoDB.Driver;

namespace MotorCredito.Infraestrutura.Mongo;

public static class IndicesMongo
{
    public static async Task CriarAsync(
        IMongoDatabase banco,
        ConfiguracaoMongo configuracao,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(banco);
        ArgumentNullException.ThrowIfNull(configuracao);

        var propostas = banco.GetCollection<MongoDB.Bson.BsonDocument>(configuracao.ColecaoPropostas);
        var indicePropostas = new CreateIndexModel<MongoDB.Bson.BsonDocument>(
            Builders<MongoDB.Bson.BsonDocument>.IndexKeys.Ascending("idProposta"),
            new CreateIndexOptions { Name = "ux_idProposta", Unique = true });
        await propostas.Indexes.CreateOneAsync(indicePropostas, null, cancellationToken);

        var auditoria = banco.GetCollection<MongoDB.Bson.BsonDocument>(configuracao.ColecaoAuditoria);
        var indiceAuditoria = new CreateIndexModel<MongoDB.Bson.BsonDocument>(
            Builders<MongoDB.Bson.BsonDocument>.IndexKeys.Combine(
                Builders<MongoDB.Bson.BsonDocument>.IndexKeys.Ascending("idProposta"),
                Builders<MongoDB.Bson.BsonDocument>.IndexKeys.Ascending("evento")),
            new CreateIndexOptions { Name = "ux_idProposta_evento", Unique = true });
        await auditoria.Indexes.CreateOneAsync(indiceAuditoria, null, cancellationToken);
    }
}
