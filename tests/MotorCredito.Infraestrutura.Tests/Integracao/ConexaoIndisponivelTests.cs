using MotorCredito.Infraestrutura.Mongo;
using Shouldly;

namespace MotorCredito.Infraestrutura.Tests.Integracao;

[Trait("Category", "Integracao")]
public sealed class ConexaoIndisponivelTests
{
    // Spec 04 - cobre RN-13, CA-07, EC-10
    [Fact]
    public async Task Deve_falhar_em_menos_de_15_segundos_Quando_mongodb_esta_indisponivel()
    {
        var inicio = DateTimeOffset.UtcNow;
        var configuracao = new ConfiguracaoMongo(
            "mongodb://localhost:1",
            "teste",
            "propostas",
            "auditoria");
        var client = FabricaClienteMongo.Criar(configuracao);

        await Should.ThrowAsync<Exception>(async () =>
        {
            await client.GetDatabase("teste")
                .RunCommandAsync<MongoDB.Bson.BsonDocument>(
                    new MongoDB.Bson.BsonDocument("ping", 1),
                    cancellationToken: CancellationToken.None);
        });

        (DateTimeOffset.UtcNow - inicio).ShouldBeLessThan(TimeSpan.FromSeconds(15));
    }
}
