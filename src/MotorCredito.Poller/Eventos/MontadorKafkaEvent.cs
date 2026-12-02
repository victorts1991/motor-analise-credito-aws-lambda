using System.Text;
using Amazon.Lambda.KafkaEvents;
using Amazon.Lambda.Serialization.SystemTextJson;

namespace MotorCredito.Poller.Eventos;

public static class MontadorKafkaEvent
{
    public static KafkaEvent Montar(IReadOnlyList<MensagemConsumida> mensagens, string bootstrapServers)
    {
        ArgumentNullException.ThrowIfNull(mensagens);
        ArgumentException.ThrowIfNullOrWhiteSpace(bootstrapServers);

        var registros = mensagens
            .GroupBy(mensagem => (mensagem.Topico, mensagem.Particao))
            .OrderBy(grupo => grupo.Key.Topico, StringComparer.Ordinal)
            .ThenBy(grupo => grupo.Key.Particao)
            .ToDictionary(
                grupo => $"{grupo.Key.Topico}-{grupo.Key.Particao}",
                grupo => (IList<KafkaEvent.KafkaEventRecord>)grupo
                    .OrderBy(mensagem => mensagem.Offset)
                    .Select(CriarRegistro)
                    .ToList());

        return new KafkaEvent
        {
            EventSource = "SelfManagedKafka",
            BootstrapServers = bootstrapServers,
            Records = registros
        };
    }

    public static string Serializar(KafkaEvent evento)
    {
        ArgumentNullException.ThrowIfNull(evento);

        using var buffer = new MemoryStream();
        new DefaultLambdaJsonSerializer().Serialize(evento, buffer);
        return Encoding.UTF8.GetString(buffer.ToArray());
    }

    private static KafkaEvent.KafkaEventRecord CriarRegistro(MensagemConsumida mensagem)
    {
        return new KafkaEvent.KafkaEventRecord
        {
            Topic = mensagem.Topico,
            Partition = mensagem.Particao,
            Offset = mensagem.Offset,
            Timestamp = mensagem.Timestamp.ToUniversalTime().ToUnixTimeMilliseconds(),
            TimestampType = "CREATE_TIME",
            Key = mensagem.Chave is null ? null : Convert.ToBase64String(mensagem.Chave),
            Value = new MemoryStream(mensagem.Valor ?? Array.Empty<byte>(), writable: false),
            Headers = []
        };
    }
}
