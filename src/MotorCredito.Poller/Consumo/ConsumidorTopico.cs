using System.Diagnostics;
using Confluent.Kafka;
using MotorCredito.Poller.Configuracao;
using MotorCredito.Poller.Eventos;
using MotorCredito.Poller.Invocacao;
using MotorCredito.Poller.Registro;

namespace MotorCredito.Poller.Consumo;

public sealed class ConsumidorTopico
{
    private readonly IConsumer<byte[]?, byte[]?> _consumidor;
    private readonly IInvocadorLambda _invocador;
    private readonly IRegistroPoller _registro;
    private readonly Mapeamento _mapeamento;
    private readonly ConfiguracaoPoller _configuracao;

    public ConsumidorTopico(
        IConsumer<byte[]?, byte[]?> consumidor,
        IInvocadorLambda invocador,
        IRegistroPoller registro,
        Mapeamento mapeamento,
        ConfiguracaoPoller configuracao)
    {
        _consumidor = consumidor;
        _invocador = invocador;
        _registro = registro;
        _mapeamento = mapeamento;
        _configuracao = configuracao;
        _consumidor.Subscribe(_mapeamento.Topico);
        _registro.ConsumidorIniciado(_mapeamento);
    }

    public async Task<bool> ProcessarProximoLoteAsync(CancellationToken cancellationToken)
    {
        var primeiraMensagem = _consumidor.Consume(TimeSpan.FromMilliseconds(_configuracao.JanelaLoteMs));
        if (primeiraMensagem is null)
        {
            return false;
        }

        var lote = new List<ConsumeResult<byte[]?, byte[]?>> { primeiraMensagem };
        var cronometro = Stopwatch.StartNew();

        while (lote.Count < _configuracao.TamanhoLote)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var tempoRestante = TimeSpan.FromMilliseconds(_configuracao.JanelaLoteMs) - cronometro.Elapsed;
            if (tempoRestante <= TimeSpan.Zero)
            {
                break;
            }

            var proximaMensagem = _consumidor.Consume(tempoRestante);
            if (proximaMensagem is null)
            {
                break;
            }

            lote.Add(proximaMensagem);
        }

        var mensagens = lote.Select(ConverterMensagem).ToArray();
        var evento = MontadorKafkaEvent.Montar(mensagens, _configuracao.KafkaBootstrapServers);
        var payload = MontadorKafkaEvent.Serializar(evento);
        var resultado = await _invocador.InvocarAsync(_mapeamento.Funcao, payload, cancellationToken);

        if (resultado.Sucesso)
        {
            ConfirmarOffsets(lote);
            RegistrarLoteEntregue(lote);
            return true;
        }

        VoltarOffsets(lote);
        RegistrarFalha(lote, resultado.Motivo);
        await Task.Delay(_configuracao.EsperaNovaTentativaMs, cancellationToken);
        return false;
    }

    public async Task ExecutarAsync(CancellationToken cancellationToken)
    {
        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                await ProcessarProximoLoteAsync(cancellationToken);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
        finally
        {
            _consumidor.Close();
        }
    }

    private static MensagemConsumida ConverterMensagem(ConsumeResult<byte[]?, byte[]?> mensagem)
    {
        return new MensagemConsumida(
            mensagem.Topic,
            mensagem.Partition.Value,
            mensagem.Offset.Value,
            DateTimeOffset.FromUnixTimeMilliseconds(mensagem.Message.Timestamp.UnixTimestampMs),
            mensagem.Message.Key,
            mensagem.Message.Value);
    }

    private void ConfirmarOffsets(IReadOnlyList<ConsumeResult<byte[]?, byte[]?>> lote)
    {
        var offsets = lote
            .GroupBy(mensagem => new TopicPartition(mensagem.Topic, mensagem.Partition))
            .Select(grupo => new TopicPartitionOffset(grupo.Key, new Offset(grupo.Max(mensagem => mensagem.Offset.Value) + 1)))
            .ToArray();

        _consumidor.Commit(offsets);
    }

    private void VoltarOffsets(IReadOnlyList<ConsumeResult<byte[]?, byte[]?>> lote)
    {
        var offsets = lote
            .GroupBy(mensagem => new TopicPartition(mensagem.Topic, mensagem.Partition))
            .Select(grupo => new TopicPartitionOffset(grupo.Key, new Offset(grupo.Min(mensagem => mensagem.Offset.Value))))
            .ToArray();

        foreach (var offset in offsets)
        {
            _consumidor.Seek(offset);
        }
    }

    private void RegistrarLoteEntregue(IReadOnlyList<ConsumeResult<byte[]?, byte[]?>> lote)
    {
        foreach (var particao in AgruparPorParticao(lote))
        {
            _registro.LoteEntregue(
                particao.Key.Topic,
                particao.Key.Partition.Value,
                particao.Min(mensagem => mensagem.Offset.Value),
                particao.Max(mensagem => mensagem.Offset.Value),
                particao.Count(),
                _mapeamento.Funcao);
        }
    }

    private void RegistrarFalha(IReadOnlyList<ConsumeResult<byte[]?, byte[]?>> lote, string motivo)
    {
        foreach (var particao in AgruparPorParticao(lote))
        {
            _registro.FalhaAoEntregarLote(
                particao.Key.Topic,
                particao.Key.Partition.Value,
                particao.Min(mensagem => mensagem.Offset.Value),
                particao.Max(mensagem => mensagem.Offset.Value),
                _mapeamento.Funcao,
                motivo);
        }
    }

    private static IEnumerable<IGrouping<TopicPartition, ConsumeResult<byte[]?, byte[]?>>> AgruparPorParticao(
        IReadOnlyList<ConsumeResult<byte[]?, byte[]?>> lote)
    {
        return lote.GroupBy(mensagem => new TopicPartition(mensagem.Topic, mensagem.Partition));
    }
}
