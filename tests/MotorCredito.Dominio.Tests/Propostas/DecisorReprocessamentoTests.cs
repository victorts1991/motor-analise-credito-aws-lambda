using MotorCredito.Dominio.Erros;
using MotorCredito.Dominio.Propostas;
using Shouldly;

namespace MotorCredito.Dominio.Tests.Propostas;

public sealed class DecisorReprocessamentoTests
{
    // Spec 04 - cobre RN-08, CA-05
    [Theory]
    [InlineData(StatusProposta.EmProcessamento, null, AcaoReprocessamento.AvaliarEPublicar)]
    [InlineData(StatusProposta.Aprovada, null, AcaoReprocessamento.SomentePublicar)]
    [InlineData(StatusProposta.Reprovada, null, AcaoReprocessamento.SomentePublicar)]
    [InlineData(StatusProposta.Aprovada, 1, AcaoReprocessamento.IgnorarDuplicata)]
    [InlineData(StatusProposta.Reprovada, 1, AcaoReprocessamento.IgnorarDuplicata)]
    public void Deve_devolver_acao_da_tabela_Quando_proposta_e_consistente(
        StatusProposta status,
        int? publicado,
        AcaoReprocessamento esperado)
    {
        var proposta = Criar(status, publicado is null ? null : Utc);

        var acao = DecisorReprocessamento.Decidir(proposta);

        acao.ShouldBe(esperado);
    }

    // Spec 04 - cobre RN-09, EC-09
    [Theory]
    [InlineData(0, "status com valor desconhecido")]
    [InlineData(1, "pontuacaoScore deve ser nulo em EM_PROCESSAMENTO")]
    [InlineData(2, "faixaRisco deve ser nulo em EM_PROCESSAMENTO")]
    [InlineData(3, "limiteAprovado deve ser nulo em EM_PROCESSAMENTO")]
    [InlineData(4, "avaliadoEm deve ser nulo em EM_PROCESSAMENTO")]
    [InlineData(5, "publicadoEm deve ser nulo em EM_PROCESSAMENTO")]
    [InlineData(6, "pontuacaoScore deve ser preenchido")]
    [InlineData(7, "faixaRisco deve ser preenchido")]
    [InlineData(8, "limiteAprovado deve ser preenchido")]
    [InlineData(9, "avaliadoEm deve ser preenchido")]
    [InlineData(10, "limiteAprovado deve ser maior que zero quando APROVADA")]
    [InlineData(11, "limiteAprovado deve ser zero quando REPROVADA")]
    public void Deve_lancar_PropostaInconsistente_Quando_invariante_e_violada(int caso, string invarianteEsperada)
    {
        var proposta = Criar(status: StatusProposta.EmProcessamento, publicadoEm: null);
        proposta = caso switch
        {
            0 => proposta with { Status = (StatusProposta)0 },
            1 => proposta with { PontuacaoScore = 700 },
            2 => proposta with { FaixaRisco = FaixaRisco.Baixo },
            3 => proposta with { LimiteAprovado = 25000m },
            4 => proposta with { AvaliadoEm = Utc },
            5 => proposta with { PublicadoEm = Utc },
            6 => Criar(StatusProposta.Aprovada, null) with { PontuacaoScore = null },
            7 => Criar(StatusProposta.Aprovada, null) with { FaixaRisco = null },
            8 => Criar(StatusProposta.Aprovada, null) with { LimiteAprovado = null },
            9 => Criar(StatusProposta.Aprovada, null) with { AvaliadoEm = null },
            10 => Criar(StatusProposta.Aprovada, null) with { LimiteAprovado = 0m },
            11 => Criar(StatusProposta.Reprovada, null) with { LimiteAprovado = 1m },
            _ => proposta
        };

        var excecao = Should.Throw<PropostaInconsistenteException>(
            () => DecisorReprocessamento.Decidir(proposta));

        excecao.Invariante.ShouldBe(invarianteEsperada);
    }

    // Spec 04 - cobre RN-09
    [Fact]
    public void Deve_nao_expor_cpf_Quando_proposta_e_inconsistente()
    {
        var proposta = Criar(StatusProposta.EmProcessamento, null) with { PontuacaoScore = 700 };

        var excecao = Should.Throw<PropostaInconsistenteException>(
            () => DecisorReprocessamento.Decidir(proposta));

        excecao.Message.ShouldNotContain(proposta.DocumentoCpf);
    }

    // Spec 04 - cobre RN-08
    [Fact]
    public void Deve_lancar_ArgumentNull_Quando_proposta_e_nula()
    {
        Should.Throw<ArgumentNullException>(() => DecisorReprocessamento.Decidir(null!));
    }

    private static DateTimeOffset Utc => new(2026, 12, 3, 10, 0, 0, TimeSpan.Zero);

    private static Proposta Criar(StatusProposta status, DateTimeOffset? publicadoEm)
    {
        var decidida = status != StatusProposta.EmProcessamento;
        return new Proposta
        {
            IdProposta = "PROP-TESTE",
            DocumentoCpf = "12345678901",
            ValorSolicitado = 25000m,
            RendaMensal = 8000m,
            Status = status,
            CriadoEm = Utc,
            PontuacaoScore = decidida ? 750 : null,
            FaixaRisco = decidida ? FaixaRisco.Baixo : null,
            LimiteAprovado = status == StatusProposta.Aprovada ? 25000m
                : status == StatusProposta.Reprovada ? 0m
                : null,
            AvaliadoEm = decidida ? Utc : null,
            PublicadoEm = publicadoEm
        };
    }
}
