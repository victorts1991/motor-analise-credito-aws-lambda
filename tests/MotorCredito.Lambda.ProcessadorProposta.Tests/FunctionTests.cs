using System.Text;
using System.Text.Json;
using Amazon.Lambda.Core;
using Amazon.Lambda.KafkaEvents;
using MotorCredito.Dominio.Observabilidade;
using NSubstitute;
using Shouldly;

namespace MotorCredito.Lambda.ProcessadorProposta.Tests;

public sealed class FunctionTests
{
    // Spec 03 — cobre RN-08
    [Theory]
    [InlineData(1, 1)]
    [InlineData(3, 2)]
    public void Deve_retornar_quantidade_de_registros_Quando_lote_tem_registros(int quantidade, int particoes)
    {
        var logger = Substitute.For<ILambdaLogger>();
        var contexto = CriarContexto(logger);
        var evento = CriarEvento(quantidade, particoes);
        var function = CriarFunction();

        var resultado = function.FunctionHandler(evento, contexto);

        resultado.ShouldBe($"processador-proposta: lote com {quantidade} registro(s)");
        var linhas = LerLinhas(logger);
        linhas.Last().GetProperty("quantidade").GetInt32().ShouldBe(quantidade);
    }

    // Spec 03 — cobre RN-08, EC-09
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Deve_retornar_zero_registros_Quando_lote_nao_tem_registros(bool recordsVazio)
    {
        var logger = Substitute.For<ILambdaLogger>();
        var contexto = CriarContexto(logger);
        var evento = new KafkaEvent
        {
            Records = recordsVazio
                ? new Dictionary<string, IList<KafkaEvent.KafkaEventRecord>>()
                : null
        };
        var function = CriarFunction();

        var resultado = function.FunctionHandler(evento, contexto);

        resultado.ShouldBe("processador-proposta: lote com 0 registro(s)");
        var linhas = LerLinhas(logger);
        linhas.Length.ShouldBe(1);
        linhas[0].GetProperty("evento").GetString().ShouldBe(EventosLog.LoteProcessado);
        linhas[0].GetProperty("quantidade").GetInt32().ShouldBe(0);
    }

    // Spec 03 — cobre RN-08
    [Fact]
    public void Deve_registrar_topico_particao_e_offset_Quando_registro_e_recebido()
    {
        var logger = Substitute.For<ILambdaLogger>();
        var contexto = CriarContexto(logger);
        var evento = CriarEvento(1, 1);
        var function = CriarFunction();

        function.FunctionHandler(evento, contexto);

        var linha = LerLinhas(logger).First();
        linha.GetProperty("topico").GetString().ShouldBe("credito.propostas.recebidas");
        linha.GetProperty("particao").GetInt32().ShouldBe(0);
        linha.GetProperty("offset").GetInt64().ShouldBe(42);
    }

    // Spec 03 — cobre RN-08, RN-04
    [Fact]
    public void Deve_nao_registrar_chave_nem_valor_Quando_registro_e_recebido()
    {
        var logger = Substitute.For<ILambdaLogger>();
        var contexto = CriarContexto(logger);
        var evento = CriarEvento(1, 1);
        var registros = evento.Records ?? throw new InvalidOperationException("O evento de teste deveria conter registros.");
        registros["credito.propostas.recebidas-0"][0].Key = "PROP-2026-001";
        registros["credito.propostas.recebidas-0"][0].Value = new MemoryStream(
            Encoding.UTF8.GetBytes("{\"documentoCpf\":\"12345678901\",\"valorSolicitado\":25000}"));
        var function = CriarFunction();

        function.FunctionHandler(evento, contexto);

        var texto = string.Join("\n", LerLinhasComoTexto(logger));
        texto.ShouldNotContain("PROP-2026-001");
        texto.ShouldNotContain("12345678901");
    }

    // Spec 03 — cobre EC-08
    [Fact]
    public void Deve_contar_registro_sem_excecao_Quando_valor_nao_e_json()
    {
        var logger = Substitute.For<ILambdaLogger>();
        var contexto = CriarContexto(logger);
        var evento = CriarEvento(1, 1);
        var registros = evento.Records ?? throw new InvalidOperationException("O evento de teste deveria conter registros.");
        registros["credito.propostas.recebidas-0"][0].Value =
            new MemoryStream(Encoding.UTF8.GetBytes("nao-e-json"));
        var function = CriarFunction();

        var resultado = function.FunctionHandler(evento, contexto);

        resultado.ShouldBe("processador-proposta: lote com 1 registro(s)");
    }

    // Spec 05 - cobre RN-05, RN-07, RN-12, CA-05
    [Fact]
    public void Deve_registrar_eventos_json_com_correlacao_Quando_lote_e_processado()
    {
        var logger = Substitute.For<ILambdaLogger>();
        var contexto = CriarContexto(logger);
        var evento = CriarEvento(2, 2);
        var function = CriarFunction();

        function.FunctionHandler(evento, contexto);

        var linhas = LerLinhas(logger);
        linhas.Length.ShouldBe(3);
        linhas.Count(linha => linha.GetProperty("evento").GetString() == EventosLog.RegistroRecebido).ShouldBe(2);
        linhas.Count(linha => linha.GetProperty("evento").GetString() == EventosLog.LoteProcessado).ShouldBe(1);
        linhas.ShouldAllBe(linha =>
            linha.GetProperty("servico").GetString() == "processador-proposta"
            && linha.GetProperty("idRequisicao").GetString() == "req-123");
    }

    // Spec 05 - cobre RN-12
    [Fact]
    public void Deve_nao_chamar_LogInformation_Quando_lote_e_processado()
    {
        var logger = Substitute.For<ILambdaLogger>();
        var contexto = CriarContexto(logger);
        var function = CriarFunction();

        function.FunctionHandler(CriarEvento(1, 1), contexto);

        var chamadas = logger.ReceivedCalls().ToArray();
        chamadas.ShouldNotBeEmpty();
        chamadas.ShouldAllBe(chamada => chamada.GetMethodInfo().Name == "LogLine");
    }

    private static Function CriarFunction()
    {
        return new Function("processador-proposta", new TempoTeste());
    }

    private sealed class TempoTeste : TimeProvider
    {
        public override long TimestampFrequency => 1000;

        public override DateTimeOffset GetUtcNow()
        {
            return new DateTimeOffset(2026, 12, 5, 13, 0, 1, TimeSpan.Zero).AddMilliseconds(200);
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

    private static KafkaEvent CriarEvento(int quantidade, int particoes)
    {
        var registrosPorParticao = Enumerable.Range(0, particoes)
            .ToDictionary(
                particao => $"credito.propostas.recebidas-{particao}",
                _ => (IList<KafkaEvent.KafkaEventRecord>)new List<KafkaEvent.KafkaEventRecord>());

        for (var indice = 0; indice < quantidade; indice++)
        {
            var particao = indice % particoes;
            registrosPorParticao[$"credito.propostas.recebidas-{particao}"].Add(new KafkaEvent.KafkaEventRecord
            {
                Topic = "credito.propostas.recebidas",
                Partition = particao,
                Offset = 42 + indice
            });
        }

        return new KafkaEvent { Records = registrosPorParticao };
    }

    private static JsonElement[] LerLinhas(ILambdaLogger logger)
    {
        return LerLinhasComoTexto(logger)
            .Select(linha => JsonDocument.Parse(linha).RootElement.Clone())
            .ToArray();
    }

    private static string[] LerLinhasComoTexto(ILambdaLogger logger)
    {
        return logger.ReceivedCalls()
            .Where(chamada => chamada.GetMethodInfo().Name == "LogLine")
            .Select(chamada => chamada.GetArguments())
            .Select(argumentos => argumentos[0]?.ToString())
            .OfType<string>()
            .ToArray();
    }
}
