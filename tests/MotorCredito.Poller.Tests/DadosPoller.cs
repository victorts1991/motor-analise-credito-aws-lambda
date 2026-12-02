using System.Text;
using Confluent.Kafka;
using MotorCredito.Poller.Configuracao;

namespace MotorCredito.Poller.Tests;

internal static class DadosPoller
{
    public static Dictionary<string, string> CriarVariaveis()
    {
        return new Dictionary<string, string>
        {
            ["KAFKA_BOOTSTRAP_SERVERS"] = "kafka:9092",
            ["TOPICO_PROPOSTAS_RECEBIDAS"] = "credito.propostas.recebidas",
            ["TOPICO_PROPOSTAS_AVALIADAS"] = "credito.propostas.avaliadas",
            ["FUNCAO_PROCESSADOR_PROPOSTA"] = "processador-proposta",
            ["FUNCAO_DESPACHANTE_NOTIFICACAO"] = "despachante-notificacao",
            ["AWS_DEFAULT_REGION"] = "us-east-1",
            ["AWS_ACCESS_KEY_ID"] = "test",
            ["AWS_SECRET_ACCESS_KEY"] = "test",
            ["POLLER_LAMBDA_ENDPOINT"] = "http://localstack:4566",
            ["POLLER_GRUPO_PROCESSADOR_PROPOSTA"] = "poller-processador-proposta",
            ["POLLER_GRUPO_DESPACHANTE_NOTIFICACAO"] = "poller-despachante-notificacao",
            ["POLLER_TAMANHO_LOTE"] = "10",
            ["POLLER_JANELA_LOTE_MS"] = "20",
            ["POLLER_ESPERA_NOVA_TENTATIVA_MS"] = "1"
        };
    }

    public static ConfiguracaoPoller CriarConfiguracao(int? tamanhoLote = null)
    {
        var variaveis = CriarVariaveis();
        if (tamanhoLote is not null)
        {
            variaveis["POLLER_TAMANHO_LOTE"] = tamanhoLote.Value.ToString();
        }

        return ConfiguracaoPoller.Ler(nome => variaveis.GetValueOrDefault(nome));
    }

    public static ConsumeResult<byte[]?, byte[]?> CriarMensagem(
        long offset,
        int particao = 0,
        string topico = "credito.propostas.recebidas",
        string? chave = "PROP-2026-001",
        string valor = """{"documentoCpf":"12345678901"}""")
    {
        return new ConsumeResult<byte[]?, byte[]?>
        {
            Topic = topico,
            Partition = new Partition(particao),
            Offset = new Offset(offset),
            Message = new Message<byte[]?, byte[]?>
            {
                Key = chave is null ? null : Encoding.UTF8.GetBytes(chave),
                Value = Encoding.UTF8.GetBytes(valor),
                Timestamp = new Timestamp(1_800_000_000_000, TimestampType.CreateTime)
            }
        };
    }
}
