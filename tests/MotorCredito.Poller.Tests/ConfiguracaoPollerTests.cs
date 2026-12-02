using MotorCredito.Poller.Configuracao;
using Shouldly;

namespace MotorCredito.Poller.Tests;

[Trait("Category", "Unitario")]
public sealed class ConfiguracaoPollerTests
{
    // Spec 03 — cobre RN-02
    [Fact]
    public void Deve_ler_configuracao_Quando_todas_as_variaveis_existem()
    {
        var variaveis = DadosPoller.CriarVariaveis();

        var configuracao = ConfiguracaoPoller.Ler(nome => variaveis.GetValueOrDefault(nome));

        configuracao.TamanhoLote.ShouldBe(10);
        configuracao.Mapeamentos.Count.ShouldBe(2);
        configuracao.Mapeamentos[0].GrupoConsumidores.ShouldBe("poller-processador-proposta");
    }

    // Spec 03 — cobre RN-02, EC-20
    [Fact]
    public void Deve_lancar_excecao_com_nome_da_variavel_Quando_variavel_falta()
    {
        var variaveis = DadosPoller.CriarVariaveis();
        variaveis.Remove("POLLER_LAMBDA_ENDPOINT");

        var excecao = Should.Throw<InvalidOperationException>(
            () => ConfiguracaoPoller.Ler(nome => variaveis.GetValueOrDefault(nome)));

        excecao.Message.ShouldContain("POLLER_LAMBDA_ENDPOINT");
    }

    // Spec 03 — cobre RN-02, EC-20
    [Theory]
    [InlineData("POLLER_TAMANHO_LOTE", "0")]
    [InlineData("POLLER_JANELA_LOTE_MS", "invalido")]
    [InlineData("POLLER_ESPERA_NOVA_TENTATIVA_MS", "-1")]
    public void Deve_lancar_excecao_com_nome_da_variavel_Quando_numero_e_invalido(string nome, string valor)
    {
        var variaveis = DadosPoller.CriarVariaveis();
        variaveis[nome] = valor;

        var excecao = Should.Throw<InvalidOperationException>(
            () => ConfiguracaoPoller.Ler(chave => variaveis.GetValueOrDefault(chave)));

        excecao.Message.ShouldContain(nome);
    }
}
