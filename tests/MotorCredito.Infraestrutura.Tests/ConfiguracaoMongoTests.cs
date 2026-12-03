using MotorCredito.Infraestrutura.Mongo;
using Shouldly;

namespace MotorCredito.Infraestrutura.Tests;

public sealed class ConfiguracaoMongoTests
{
    // Spec 04 - cobre RN-13
    [Fact]
    public void Deve_ler_configuracao_Quando_todas_as_variaveis_existem()
    {
        var valores = new Dictionary<string, string?>
        {
            ["MONGODB_URI"] = "mongodb://localhost:27017",
            ["MONGODB_DATABASE"] = "motor",
            ["COLECAO_PROPOSTAS"] = "propostas",
            ["COLECAO_AUDITORIA_PROPOSTAS"] = "auditoria"
        };

        var configuracao = ConfiguracaoMongo.Ler(nome => valores.GetValueOrDefault(nome));

        configuracao.Uri.ShouldBe("mongodb://localhost:27017");
        configuracao.BancoDeDados.ShouldBe("motor");
        configuracao.ColecaoPropostas.ShouldBe("propostas");
        configuracao.ColecaoAuditoria.ShouldBe("auditoria");
    }

    // Spec 04 - cobre RN-13, EC-15
    [Theory]
    [InlineData("MONGODB_URI", false)]
    [InlineData("MONGODB_URI", true)]
    [InlineData("MONGODB_DATABASE", false)]
    [InlineData("MONGODB_DATABASE", true)]
    [InlineData("COLECAO_PROPOSTAS", false)]
    [InlineData("COLECAO_PROPOSTAS", true)]
    [InlineData("COLECAO_AUDITORIA_PROPOSTAS", false)]
    [InlineData("COLECAO_AUDITORIA_PROPOSTAS", true)]
    public void Deve_lancar_com_nome_da_variavel_Quando_variavel_falta(string nome, bool vazia)
    {
        var valores = new Dictionary<string, string?>
        {
            ["MONGODB_URI"] = "mongodb://localhost:27017",
            ["MONGODB_DATABASE"] = "motor",
            ["COLECAO_PROPOSTAS"] = "propostas",
            ["COLECAO_AUDITORIA_PROPOSTAS"] = "auditoria"
        };
        if (vazia)
            valores[nome] = string.Empty;
        else
            valores.Remove(nome);

        var excecao = Should.Throw<InvalidOperationException>(() =>
            ConfiguracaoMongo.Ler(chave => valores.GetValueOrDefault(chave)));

        excecao.Message.ShouldContain(nome);
    }
}
