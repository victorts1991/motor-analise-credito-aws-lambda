using MotorCredito.Dominio.Observabilidade;
using Shouldly;

namespace MotorCredito.Dominio.Tests.Observabilidade;

public sealed class ServicoLogTests
{
    // Spec 05 - cobre RN-05
    [Fact]
    public void Deve_ler_nome_do_servico_Quando_variavel_existe()
    {
        var resultado = ServicoLog.Ler(nome =>
            nome == "AWS_LAMBDA_FUNCTION_NAME" ? "processador-proposta" : null);

        resultado.ShouldBe("processador-proposta");
    }

    // Spec 05 - cobre RN-05, EC-09
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Deve_lancar_com_nome_da_variavel_Quando_variavel_falta(bool vazia)
    {
        var excecao = Should.Throw<InvalidOperationException>(() =>
            ServicoLog.Ler(_ => vazia ? string.Empty : null));

        excecao.Message.ShouldContain("AWS_LAMBDA_FUNCTION_NAME");
    }
}
