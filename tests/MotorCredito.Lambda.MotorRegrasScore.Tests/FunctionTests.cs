using System.Text;
using System.Text.Json;
using Amazon.Lambda.Core;
using MotorCredito.Dominio.Erros;
using MotorCredito.Dominio.Observabilidade;
using MotorCredito.Dominio.Propostas;
using MotorCredito.Dominio.Serializacao;
using MotorCredito.Dominio.Score;
using NSubstitute;
using Shouldly;

namespace MotorCredito.Lambda.MotorRegrasScore.Tests;

public sealed class FunctionTests
{
    // Spec 06 - cobre RN-11, CA-04
    [Fact]
    public void Deve_devolver_json_do_contrato_Quando_entrada_e_valida()
    {
        var logger = Substitute.For<ILambdaLogger>();
        var contexto = CriarContexto(logger);
        var function = CriarFunction();
        using var entrada = CriarStream(
            """{"idProposta":"PROP-2026-001","valorSolicitado":25000,"rendaMensal":8000}""");

        using var saida = function.FunctionHandler(entrada, contexto);
        var resposta = JsonSerializer.Deserialize(
            saida,
            MotorCreditoJsonContext.Default.AvaliacaoScoreResponse);
        var texto = Encoding.UTF8.GetString(((MemoryStream)saida).ToArray());

        resposta.ShouldBe(new AvaliacaoScoreResponse(
            "PROP-2026-001",
            DecisaoCredito.Aprovada,
            750,
            FaixaRisco.Baixo,
            25000m));
        texto.ShouldContain("\"decisao\":\"APROVADA\"");
    }

    // Spec 06 - cobre RN-12, CA-05
    [Fact]
    public void Deve_registrar_score_calculado_com_idProposta_e_decisao_Quando_avaliacao_termina()
    {
        var logger = Substitute.For<ILambdaLogger>();
        var contexto = CriarContexto(logger);
        var function = CriarFunction();
        using var entrada = CriarStream(
            """{"idProposta":"PROP-2026-001","valorSolicitado":25000,"rendaMensal":8000}""");

        using var saida = function.FunctionHandler(entrada, contexto);

        var linha = LerLinhas(logger).Single();
        linha.GetProperty("evento").GetString().ShouldBe(EventosLog.ScoreCalculado);
        linha.GetProperty("idProposta").GetString().ShouldBe("PROP-2026-001");
        linha.GetProperty("decisao").GetString().ShouldBe("APROVADA");
        linha.GetProperty("duracaoMs").GetInt64().ShouldBeGreaterThanOrEqualTo(0);
        linha.GetProperty("servico").GetString().ShouldBe("motor-regras-score");
        var texto = LerLinhasComoTexto(logger);
        texto.ShouldNotContain("valorSolicitado");
        texto.ShouldNotContain("rendaMensal");
    }

    // Spec 06 - cobre RN-10, RN-12, CA-05
    [Theory]
    [InlineData("{", "payload inválido")]
    [InlineData("""{"valorSolicitado":25000,"rendaMensal":8000}""", "payload inválido")]
    [InlineData("""{"idProposta":"PROP-1","valorSolicitado":0,"rendaMensal":8000}""", "valorSolicitado")]
    public void Deve_lancar_e_registrar_score_recusado_Quando_entrada_e_invalida(
        string json,
        string motivoEsperado)
    {
        var logger = Substitute.For<ILambdaLogger>();
        var contexto = CriarContexto(logger);
        var function = CriarFunction();
        using var entrada = CriarStream(json);

        var excecao = Should.Throw<EntradaScoreInvalidaException>(
            () => function.FunctionHandler(entrada, contexto));

        var linha = LerLinhas(logger).Single();
        linha.GetProperty("nivel").GetString().ShouldBe("ERROR");
        linha.GetProperty("evento").GetString().ShouldBe(EventosLog.ScoreRecusado);
        var motivo = linha.GetProperty("motivo").GetString()
            ?? throw new InvalidOperationException("O log de recusa deveria conter motivo.");
        motivo.ShouldContain(motivoEsperado);
        excecao.Erros.ShouldNotBeEmpty();
    }

    // Spec 06 - cobre RN-10, RN-12
    [Fact]
    public void Deve_nao_registrar_valores_Quando_entrada_e_invalida()
    {
        var logger = Substitute.For<ILambdaLogger>();
        var contexto = CriarContexto(logger);
        var function = CriarFunction();
        using var entrada = CriarStream(
            """{"idProposta":"PROP-1","valorSolicitado":123.456,"rendaMensal":8000}""");

        var excecao = Should.Throw<EntradaScoreInvalidaException>(
            () => function.FunctionHandler(entrada, contexto));

        var texto = LerLinhasComoTexto(logger);
        texto.ShouldNotContain("123.456");
        excecao.Message.ShouldNotContain("123.456");
    }

    private static Function CriarFunction()
    {
        return new Function("motor-regras-score", new TempoTeste());
    }

    private sealed class TempoTeste : TimeProvider
    {
        public override long TimestampFrequency => 1000;

        public override DateTimeOffset GetUtcNow()
        {
            return new DateTimeOffset(2026, 12, 12, 11, 35, 8, TimeSpan.Zero).AddMilliseconds(818);
        }

        public override long GetTimestamp()
        {
            return 100;
        }
    }

    private static ILambdaContext CriarContexto(ILambdaLogger logger)
    {
        var contexto = Substitute.For<ILambdaContext>();
        contexto.Logger.Returns(logger);
        contexto.AwsRequestId.Returns("req-123");
        return contexto;
    }

    private static MemoryStream CriarStream(string json)
    {
        return new MemoryStream(Encoding.UTF8.GetBytes(json));
    }

    private static JsonElement[] LerLinhas(ILambdaLogger logger)
    {
        return LerLinhasComoTexto(logger)
            .Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Select(linha =>
            {
                using var documento = JsonDocument.Parse(linha);
                return documento.RootElement.Clone();
            })
            .ToArray();
    }

    private static string LerLinhasComoTexto(ILambdaLogger logger)
    {
        var linhas = logger.ReceivedCalls()
            .Where(chamada => chamada.GetMethodInfo().Name == "LogLine")
            .Select(chamada => chamada.GetArguments()[0]?.ToString())
            .OfType<string>()
            .ToArray();
        return string.Join('\n', linhas);
    }
}
