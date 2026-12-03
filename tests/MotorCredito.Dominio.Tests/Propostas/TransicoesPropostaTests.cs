using MotorCredito.Dominio.Erros;
using MotorCredito.Dominio.Propostas;
using Shouldly;

namespace MotorCredito.Dominio.Tests.Propostas;

public sealed class TransicoesPropostaTests
{
    // Spec 04 - cobre RN-05
    [Theory]
    [InlineData(DecisaoCredito.Aprovada, StatusProposta.Aprovada)]
    [InlineData(DecisaoCredito.Reprovada, StatusProposta.Reprovada)]
    public void Deve_converter_decisao_em_status_Quando_decisao_e_definida(
        DecisaoCredito decisao,
        StatusProposta status)
    {
        TransicoesProposta.StatusDaDecisao(decisao).ShouldBe(status);
    }

    // Spec 04 - cobre RN-05
    [Fact]
    public void Deve_lancar_Quando_decisao_nao_e_definida()
    {
        Should.Throw<ArgumentOutOfRangeException>(
            () => TransicoesProposta.StatusDaDecisao((DecisaoCredito)0));
    }

    // Spec 04 - cobre RN-10
    [Fact]
    public void Deve_herdar_de_MotorCreditoException_Quando_excecao_e_de_dominio()
    {
        var excecao = new PropostaInconsistenteException("PROP-1", "status");

        excecao.ShouldBeAssignableTo<MotorCreditoException>();
    }
}
