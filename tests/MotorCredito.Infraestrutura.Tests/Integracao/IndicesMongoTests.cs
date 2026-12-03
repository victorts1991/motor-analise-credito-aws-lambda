using MotorCredito.Infraestrutura.Mongo;
using Shouldly;

namespace MotorCredito.Infraestrutura.Tests.Integracao;

[Collection("MongoDB")]
[Trait("Category", "Integracao")]
public sealed class IndicesMongoTests : IClassFixture<FixtureMongo>
{
    private readonly FixtureMongo _fixture;

    public IndicesMongoTests(FixtureMongo fixture)
    {
        _fixture = fixture;
    }

    // Spec 04 - cobre RN-03, CA-03
    [Fact]
    public async Task Deve_criar_indices_unicos_com_nomes_fixos_Quando_indices_sao_criados()
    {
        var configuracao = Configuracao("teste");
        await IndicesMongo.CriarAsync(_fixture.Banco, configuracao, CancellationToken.None);

        var propostas = await _fixture.Banco.GetCollection<MongoDB.Bson.BsonDocument>(configuracao.ColecaoPropostas)
            .Indexes.ListAsync();
        var nomes = new List<MongoDB.Bson.BsonDocument>();
        while (await propostas.MoveNextAsync())
            nomes.AddRange(propostas.Current);

        nomes.Any(indice => indice["name"].AsString == "ux_idProposta").ShouldBeTrue();
    }

    // Spec 04 - cobre RN-03, EC-13
    [Fact]
    public async Task Deve_nao_falhar_Quando_indices_sao_criados_duas_vezes()
    {
        var configuracao = Configuracao("duas");

        await IndicesMongo.CriarAsync(_fixture.Banco, configuracao, CancellationToken.None);
        await IndicesMongo.CriarAsync(_fixture.Banco, configuracao, CancellationToken.None);
    }

    // Spec 04 - cobre RN-03, EC-14
    [Fact]
    public async Task Deve_falhar_Quando_colecao_ja_tem_idProposta_duplicado()
    {
        var configuracao = Configuracao("duplicada");
        var colecao = _fixture.Banco.GetCollection<MongoDB.Bson.BsonDocument>(configuracao.ColecaoPropostas);
        await colecao.InsertManyAsync(new[]
        {
            new MongoDB.Bson.BsonDocument { ["idProposta"] = "PROP-DUP" },
            new MongoDB.Bson.BsonDocument { ["idProposta"] = "PROP-DUP" }
        });

        await Should.ThrowAsync<MongoDB.Driver.MongoException>(
            () => IndicesMongo.CriarAsync(_fixture.Banco, configuracao, CancellationToken.None));
    }

    private static ConfiguracaoMongo Configuracao(string banco)
    {
        return new ConfiguracaoMongo("mongodb://localhost", banco, $"propostas_{banco}", $"auditoria_{banco}");
    }
}
