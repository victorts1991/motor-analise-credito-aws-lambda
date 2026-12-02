using Amazon.Lambda.Core;
using Amazon.Lambda.KafkaEvents;
using NSubstitute;
using Shouldly;
using System.Text;

namespace MotorCredito.Lambda.DespachanteNotificacao.Tests;

public sealed class FunctionTests
{
    // Spec 03 — cobre RN-08
    [Theory]
    [InlineData(1, 1)]
    [InlineData(3, 2)]
    public void Deve_retornar_quantidade_de_registros_Quando_lote_tem_registros(int quantidade, int particoes)
    {
        var logger = Substitute.For<ILambdaLogger>();
        var contexto = Substitute.For<ILambdaContext>();
        contexto.Logger.Returns(logger);
        var evento = CriarEvento(quantidade, particoes);
        var function = new Function();

        var resultado = function.FunctionHandler(evento, contexto);

        resultado.ShouldBe($"despachante-notificacao: lote com {quantidade} registro(s)");
        logger.Received(1).LogInformation(resultado);
    }

    // Spec 03 — cobre RN-08, EC-09
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Deve_retornar_zero_registros_Quando_lote_nao_tem_registros(bool recordsVazio)
    {
        var logger = Substitute.For<ILambdaLogger>();
        var contexto = Substitute.For<ILambdaContext>();
        contexto.Logger.Returns(logger);
        var evento = new KafkaEvent
        {
            Records = recordsVazio
                ? new Dictionary<string, IList<KafkaEvent.KafkaEventRecord>>()
                : null
        };
        var function = new Function();

        var resultado = function.FunctionHandler(evento, contexto);

        resultado.ShouldBe("despachante-notificacao: lote com 0 registro(s)");
        logger.Received(1).LogInformation(resultado);
    }

    // Spec 03 — cobre RN-08
    [Fact]
    public void Deve_registrar_topico_particao_e_offset_Quando_registro_e_recebido()
    {
        var logger = Substitute.For<ILambdaLogger>();
        var contexto = Substitute.For<ILambdaContext>();
        contexto.Logger.Returns(logger);
        var evento = CriarEvento(1, 1);
        var function = new Function();

        function.FunctionHandler(evento, contexto);

        logger.Received(1).LogInformation(
            "despachante-notificacao: registro recebido (topico=credito.propostas.avaliadas, particao=0, offset=42)");
    }

    // Spec 03 — cobre RN-08, RN-03
    [Fact]
    public void Deve_nao_registrar_chave_nem_valor_Quando_registro_e_recebido()
    {
        var logger = Substitute.For<ILambdaLogger>();
        var contexto = Substitute.For<ILambdaContext>();
        contexto.Logger.Returns(logger);
        var evento = CriarEvento(1, 1);
        var registros = evento.Records ?? throw new InvalidOperationException("O evento de teste deveria conter registros.");
        registros["credito.propostas.avaliadas-0"][0].Key = "PROP-2026-001";
        registros["credito.propostas.avaliadas-0"][0].Value = new MemoryStream(
            Encoding.UTF8.GetBytes("{\"documentoCpf\":\"12345678901\",\"valorSolicitado\":25000}"));
        var function = new Function();

        function.FunctionHandler(evento, contexto);

        var mensagens = logger.ReceivedCalls()
            .SelectMany(chamada => chamada.GetArguments())
            .OfType<string>();
        mensagens.ShouldNotContain(mensagem => mensagem.Contains("PROP-2026-001", StringComparison.Ordinal));
        mensagens.ShouldNotContain(mensagem => mensagem.Contains("12345678901", StringComparison.Ordinal));
    }

    // Spec 03 — cobre EC-08
    [Fact]
    public void Deve_contar_registro_sem_excecao_Quando_valor_nao_e_json()
    {
        var contexto = Substitute.For<ILambdaContext>();
        var evento = CriarEvento(1, 1);
        var registros = evento.Records ?? throw new InvalidOperationException("O evento de teste deveria conter registros.");
        registros["credito.propostas.avaliadas-0"][0].Value =
            new MemoryStream(Encoding.UTF8.GetBytes("nao-e-json"));
        var function = new Function();

        var resultado = function.FunctionHandler(evento, contexto);

        resultado.ShouldBe("despachante-notificacao: lote com 1 registro(s)");
    }

    private static KafkaEvent CriarEvento(int quantidade, int particoes)
    {
        var registrosPorParticao = Enumerable.Range(0, particoes)
            .ToDictionary(
                particao => $"credito.propostas.avaliadas-{particao}",
                _ => (IList<KafkaEvent.KafkaEventRecord>)new List<KafkaEvent.KafkaEventRecord>());

        for (var indice = 0; indice < quantidade; indice++)
        {
            var particao = indice % particoes;
            registrosPorParticao[$"credito.propostas.avaliadas-{particao}"].Add(new KafkaEvent.KafkaEventRecord
            {
                Topic = "credito.propostas.avaliadas",
                Partition = particao,
                Offset = 42 + indice
            });
        }

        return new KafkaEvent { Records = registrosPorParticao };
    }
}
