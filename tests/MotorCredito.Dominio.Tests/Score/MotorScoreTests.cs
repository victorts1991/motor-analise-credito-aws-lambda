using MotorCredito.Dominio.Contratos;
using MotorCredito.Dominio.Erros;
using MotorCredito.Dominio.Eventos;
using MotorCredito.Dominio.Propostas;
using MotorCredito.Dominio.Score;
using Shouldly;

namespace MotorCredito.Dominio.Tests.Score;

public sealed class MotorScoreTests
{
    // Spec 06 - cobre RN-02 a RN-06, CA-02, EC-01
    [Theory]
    [MemberData(nameof(CasosDaTabela))]
    public void Deve_calcular_score_faixa_decisao_e_limite_Quando_entrada_e_valida(
        decimal valor,
        decimal renda,
        int score,
        FaixaRisco faixa,
        DecisaoCredito decisao,
        decimal limite)
    {
        var resultado = MotorScore.Avaliar(new AvaliacaoScoreRequest("PROP-2026-001", valor, renda));

        resultado.PontuacaoScore.ShouldBe(score);
        resultado.FaixaRisco.ShouldBe(faixa);
        resultado.Decisao.ShouldBe(decisao);
        resultado.LimiteAprovado.ShouldBe(limite);
    }

    // Spec 06 - cobre RN-06, EC-02
    [Fact]
    public void Deve_truncar_capacidade_Quando_aprovacao_e_parcial()
    {
        var resultado = MotorScore.Avaliar(new AvaliacaoScoreRequest("PROP-2026-001", 6000m, 1234.57m));

        resultado.Decisao.ShouldBe(DecisaoCredito.Aprovada);
        resultado.FaixaRisco.ShouldBe(FaixaRisco.Medio);
        resultado.LimiteAprovado.ShouldBe(5925.93m);
    }

    // Spec 06 - cobre RN-06, EC-03
    [Fact]
    public void Deve_ter_limite_positivo_Quando_aprovacao_parcial_tem_renda_minima()
    {
        var resultado = MotorScore.Avaliar(new AvaliacaoScoreRequest("PROP-2026-001", 0.06m, 0.01m));

        resultado.Decisao.ShouldBe(DecisaoCredito.Aprovada);
        resultado.FaixaRisco.ShouldBe(FaixaRisco.Medio);
        resultado.LimiteAprovado.ShouldBe(0.04m);
    }

    // Spec 06 - cobre RN-08, EC-04
    [Theory]
    [MemberData(nameof(CasosExtremos))]
    public void Deve_avaliar_sem_estouro_Quando_valores_sao_extremos(
        AvaliacaoScoreRequest request,
        int score,
        FaixaRisco faixa,
        DecisaoCredito decisao,
        decimal limite)
    {
        var resultado = MotorScore.Avaliar(request);

        resultado.IdProposta.ShouldBe("PROP-2026-001");
        resultado.PontuacaoScore.ShouldBe(score);
        resultado.FaixaRisco.ShouldBe(faixa);
        resultado.Decisao.ShouldBe(decisao);
        resultado.LimiteAprovado.ShouldBe(limite);
    }

    // Spec 06 - cobre RN-07, CA-03
    [Theory]
    [MemberData(nameof(CombinacoesValidas))]
    public void Deve_produzir_resposta_valida_pelo_contrato_Quando_entrada_e_valida(
        decimal valor,
        decimal renda)
    {
        var request = new AvaliacaoScoreRequest("PROP-2026-001", valor, renda);

        var resposta = MotorScore.Avaliar(request);
        var evento = new PropostaAvaliadaEvent(
            resposta.IdProposta,
            resposta.Decisao,
            resposta.PontuacaoScore,
            resposta.FaixaRisco,
            resposta.LimiteAprovado,
            new DateTimeOffset(2026, 12, 12, 11, 35, 8, TimeSpan.Zero).AddMilliseconds(818));

        var erros = ValidadorPropostaAvaliada.Validar(evento);

        erros.ShouldBeEmpty();
        resposta.IdProposta.ShouldBe(request.IdProposta);
    }

    // Spec 06 - cobre RN-08
    [Fact]
    public void Deve_devolver_mesmo_resultado_Quando_mesma_entrada_e_avaliada_duas_vezes()
    {
        var request = new AvaliacaoScoreRequest("PROP-2026-001", 60000m, 10000m);

        var primeira = MotorScore.Avaliar(request);
        var segunda = MotorScore.Avaliar(request);

        primeira.ShouldBe(segunda);
    }

    // Spec 06 - cobre RN-09, RN-10, EC-05
    [Theory]
    [MemberData(nameof(EntradasInvalidas))]
    public void Deve_lancar_EntradaScoreInvalida_sem_valores_Quando_entrada_viola_regras(
        AvaliacaoScoreRequest request,
        string valorEnviado)
    {
        var excecao = Should.Throw<EntradaScoreInvalidaException>(
            () => MotorScore.Avaliar(request));

        excecao.Message.ShouldNotContain(valorEnviado);
    }

    // Spec 06 - cobre RN-09, RN-10, EC-05
    [Fact]
    public void Deve_lancar_EntradaScoreInvalida_Quando_idProposta_e_vazio()
    {
        Should.Throw<EntradaScoreInvalidaException>(
            () => MotorScore.Avaliar(new AvaliacaoScoreRequest("", 25000m, 8000m)));
    }

    // Spec 06 - cobre RN-08
    [Fact]
    public void Deve_lancar_ArgumentNull_Quando_request_e_nulo()
    {
        Should.Throw<ArgumentNullException>(() => MotorScore.Avaliar(null!));
    }

    // Spec 06 - cobre RN-10
    [Fact]
    public void Deve_herdar_de_MotorCreditoException_Quando_entrada_e_invalida()
    {
        var excecao = new EntradaScoreInvalidaException(
            [new ErroValidacao("valorSolicitado", "deve ser maior que zero")]);

        excecao.ShouldBeAssignableTo<MotorCreditoException>();
    }

    public static TheoryData<decimal, decimal, int, FaixaRisco, DecisaoCredito, decimal> CasosDaTabela => new()
    {
        { 24000m, 10000m, 900, FaixaRisco.Baixo, DecisaoCredito.Aprovada, 24000m },
        { 24000.01m, 10000m, 750, FaixaRisco.Baixo, DecisaoCredito.Aprovada, 24000.01m },
        { 48000m, 10000m, 750, FaixaRisco.Baixo, DecisaoCredito.Aprovada, 48000m },
        { 48000.01m, 10000m, 600, FaixaRisco.Medio, DecisaoCredito.Aprovada, 48000m },
        { 72000m, 10000m, 600, FaixaRisco.Medio, DecisaoCredito.Aprovada, 48000m },
        { 72000.01m, 10000m, 450, FaixaRisco.Alto, DecisaoCredito.Reprovada, 0m },
        { 96000m, 10000m, 450, FaixaRisco.Alto, DecisaoCredito.Reprovada, 0m },
        { 96000.01m, 10000m, 300, FaixaRisco.Alto, DecisaoCredito.Reprovada, 0m },
        { 120000m, 10000m, 300, FaixaRisco.Alto, DecisaoCredito.Reprovada, 0m },
        { 120000.01m, 10000m, 150, FaixaRisco.Alto, DecisaoCredito.Reprovada, 0m },
        { 25000m, 8000m, 750, FaixaRisco.Baixo, DecisaoCredito.Aprovada, 25000m }
    };

    public static TheoryData<decimal, decimal> CombinacoesValidas => new()
    {
        { 24000m, 10000m },
        { 24000.01m, 10000m },
        { 48000m, 10000m },
        { 48000.01m, 10000m },
        { 60000m, 10000m },
        { 72000m, 10000m },
        { 72000.01m, 10000m },
        { 96000m, 10000m },
        { 120000m, 10000m },
        { 150000m, 10000m },
        { 6000m, 1234.57m },
        { 0.06m, 0.01m }
    };

    public static TheoryData<AvaliacaoScoreRequest, int, FaixaRisco, DecisaoCredito, decimal> CasosExtremos => new()
    {
        {
            new AvaliacaoScoreRequest("PROP-2026-001", 0.01m, decimal.MaxValue),
            900,
            FaixaRisco.Baixo,
            DecisaoCredito.Aprovada,
            0.01m
        },
        {
            new AvaliacaoScoreRequest("PROP-2026-001", decimal.MaxValue, 0.01m),
            150,
            FaixaRisco.Alto,
            DecisaoCredito.Reprovada,
            0m
        }
    };

    public static TheoryData<AvaliacaoScoreRequest, string> EntradasInvalidas => new()
    {
        { new AvaliacaoScoreRequest("PROP 1", 25000m, 8000m), "PROP 1" },
        { new AvaliacaoScoreRequest("PROP-1", 0m, 8000m), "0" },
        { new AvaliacaoScoreRequest("PROP-1", -0.01m, 8000m), "-0.01" },
        { new AvaliacaoScoreRequest("PROP-1", 25000m, 0m), "0" },
        { new AvaliacaoScoreRequest("PROP-1", 25000.001m, 8000m), "25000.001" },
        { new AvaliacaoScoreRequest("PROP-1", 25000m, 8000.001m), "8000.001" }
    };
}
