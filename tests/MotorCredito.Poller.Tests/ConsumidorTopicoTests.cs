using System.Text.Json;
using Confluent.Kafka;
using MotorCredito.Poller.Configuracao;
using MotorCredito.Poller.Consumo;
using MotorCredito.Poller.Invocacao;
using MotorCredito.Poller.Registro;
using NSubstitute;
using Shouldly;

namespace MotorCredito.Poller.Tests;

[Trait("Category", "Unitario")]
public sealed class ConsumidorTopicoTests
{
    // Spec 03 — cobre RN-14
    [Fact]
    public async Task Deve_nao_invocar_Quando_nenhuma_mensagem_chega_na_janela()
    {
        var consumidor = CriarConsumidorSemMensagens();
        var invocador = Substitute.For<IInvocadorLambda>();
        var processador = CriarConsumidorTopico(consumidor, invocador);

        var entregou = await processador.ProcessarProximoLoteAsync(CancellationToken.None);

        entregou.ShouldBeFalse();
        await invocador.DidNotReceive().InvocarAsync(
            Arg.Any<string>(),
            Arg.Any<string>(),
            Arg.Any<CancellationToken>());
    }

    // Spec 03 — cobre RN-14, RN-15
    [Fact]
    public async Task Deve_terminar_Quando_token_e_cancelado_sem_mensagens_no_topico()
    {
        var consumidor = CriarConsumidorSemMensagens();
        var invocador = Substitute.For<IInvocadorLambda>();
        var processador = CriarConsumidorTopico(consumidor, invocador);
        var consumoIniciado = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        consumidor.When(x => x.Consume(Arg.Any<TimeSpan>()))
            .Do(_ => consumoIniciado.TrySetResult());
        using var cancelamento = new CancellationTokenSource();

        var execucao = Task.Run(() => processador.ExecutarAsync(cancelamento.Token));
        await consumoIniciado.Task.WaitAsync(TimeSpan.FromSeconds(5));
        cancelamento.Cancel();
        await execucao.WaitAsync(TimeSpan.FromSeconds(5));

        consumidor.Received(1).Close();
        await invocador.DidNotReceive().InvocarAsync(
            Arg.Any<string>(),
            Arg.Any<string>(),
            Arg.Any<CancellationToken>());
    }

    // Spec 03 — cobre RN-14
    [Fact]
    public async Task Deve_respeitar_tamanho_maximo_Quando_ha_mais_mensagens_que_o_lote()
    {
        var consumidor = Substitute.For<IConsumer<byte[]?, byte[]?>>();
        var mensagens = new Queue<ConsumeResult<byte[]?, byte[]?>?>(
        [
            DadosPoller.CriarMensagem(1),
            DadosPoller.CriarMensagem(2),
            DadosPoller.CriarMensagem(3)
        ]);
        consumidor.Consume(Arg.Any<TimeSpan>()).Returns(_ => mensagens.Dequeue());
        var invocador = Substitute.For<IInvocadorLambda>();
        string? payload = null;
        invocador.InvocarAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(chamada =>
            {
                payload = chamada.ArgAt<string>(1);
                return Task.FromResult(new ResultadoInvocacao(true, string.Empty));
            });
        var processador = CriarConsumidorTopico(consumidor, invocador, DadosPoller.CriarConfiguracao(2));

        await processador.ProcessarProximoLoteAsync(CancellationToken.None);

        consumidor.Received(2).Consume(Arg.Any<TimeSpan>());
        using var documento = JsonDocument.Parse(payload ?? throw new InvalidOperationException("O poller não serializou o lote."));
        documento.RootElement.GetProperty("Records").GetProperty("credito.propostas.recebidas-0").GetArrayLength().ShouldBe(2);
    }

    // Spec 03 — cobre RN-15, CA-15
    [Fact]
    public async Task Deve_confirmar_ultimo_offset_mais_um_Quando_invocacao_tem_sucesso()
    {
        var consumidor = CriarConsumidorComMensagens(
            DadosPoller.CriarMensagem(3, particao: 0),
            DadosPoller.CriarMensagem(5, particao: 0),
            DadosPoller.CriarMensagem(7, particao: 1));
        var invocador = CriarInvocador(true);
        var processador = CriarConsumidorTopico(consumidor, invocador);

        var entregou = await processador.ProcessarProximoLoteAsync(CancellationToken.None);

        entregou.ShouldBeTrue();
        consumidor.Received(1).Commit(Arg.Is<IEnumerable<TopicPartitionOffset>>(
            offsets =>
                offsets.Count() == 2
                && offsets.Any(offset => offset.TopicPartition.Partition.Value == 0 && offset.Offset.Value == 6)
                && offsets.Any(offset => offset.TopicPartition.Partition.Value == 1 && offset.Offset.Value == 8)));
    }

    // Spec 03 — cobre RN-15, CA-16, EC-16
    [Fact]
    public async Task Deve_nao_confirmar_e_voltar_offsets_Quando_invocacao_falha()
    {
        var consumidor = CriarConsumidorComMensagens(DadosPoller.CriarMensagem(3), DadosPoller.CriarMensagem(5));
        var invocador = CriarInvocador(false);
        var processador = CriarConsumidorTopico(consumidor, invocador);

        var entregou = await processador.ProcessarProximoLoteAsync(CancellationToken.None);

        entregou.ShouldBeFalse();
        consumidor.DidNotReceive().Commit(Arg.Any<IEnumerable<TopicPartitionOffset>>());
        consumidor.Received(1).Seek(Arg.Is<TopicPartitionOffset>(offset => offset.Offset.Value == 3));
    }

    // Spec 03 — cobre RN-17
    [Fact]
    public async Task Deve_nao_registrar_chave_nem_valor_Quando_lote_e_processado()
    {
        var consumidor = CriarConsumidorComMensagens(
            DadosPoller.CriarMensagem(1, chave: "PROP-2026-001", valor: """{"documentoCpf":"12345678901"}"""));
        var invocador = CriarInvocador(true);
        var escritor = new StringWriter();
        var saidaOriginal = Console.Out;
        Console.SetOut(escritor);
        try
        {
            var processador = new ConsumidorTopico(
                consumidor,
                invocador,
                new RegistroPollerConsole(),
                DadosPoller.CriarConfiguracao().Mapeamentos[0],
                DadosPoller.CriarConfiguracao());

            await processador.ProcessarProximoLoteAsync(CancellationToken.None);
        }
        finally
        {
            Console.SetOut(saidaOriginal);
        }

        escritor.ToString().ShouldNotContain("PROP-2026-001");
        escritor.ToString().ShouldNotContain("12345678901");
    }

    private static IConsumer<byte[]?, byte[]?> CriarConsumidorSemMensagens()
    {
        var consumidor = Substitute.For<IConsumer<byte[]?, byte[]?>>();
        return consumidor;
    }

    private static IConsumer<byte[]?, byte[]?> CriarConsumidorComMensagens(
        params ConsumeResult<byte[]?, byte[]?>[] mensagens)
    {
        var consumidor = Substitute.For<IConsumer<byte[]?, byte[]?>>();
        var fila = new Queue<ConsumeResult<byte[]?, byte[]?>?>(mensagens.Cast<ConsumeResult<byte[]?, byte[]?>?>().Append(null));
        consumidor.Consume(Arg.Any<TimeSpan>()).Returns(_ => fila.Dequeue());
        return consumidor;
    }

    private static IInvocadorLambda CriarInvocador(bool sucesso)
    {
        var invocador = Substitute.For<IInvocadorLambda>();
        invocador.InvocarAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new ResultadoInvocacao(sucesso, sucesso ? string.Empty : "FunctionError")));
        return invocador;
    }

    private static ConsumidorTopico CriarConsumidorTopico(
        IConsumer<byte[]?, byte[]?> consumidor,
        IInvocadorLambda invocador,
        ConfiguracaoPoller? configuracao = null)
    {
        return new ConsumidorTopico(
            consumidor,
            invocador,
            Substitute.For<IRegistroPoller>(),
            (configuracao ?? DadosPoller.CriarConfiguracao()).Mapeamentos[0],
            configuracao ?? DadosPoller.CriarConfiguracao());
    }
}
