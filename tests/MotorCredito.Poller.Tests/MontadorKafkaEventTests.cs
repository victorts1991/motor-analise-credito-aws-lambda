using System.Text;
using System.Text.Json;
using Amazon.Lambda.KafkaEvents;
using Amazon.Lambda.Serialization.SystemTextJson;
using MotorCredito.Poller.Eventos;
using Shouldly;

namespace MotorCredito.Poller.Tests;

[Trait("Category", "Unitario")]
public sealed class MontadorKafkaEventTests
{
    // Spec 03 — cobre RN-14
    [Fact]
    public void Deve_agrupar_registros_por_topico_e_particao_Quando_lote_tem_varias_particoes()
    {
        var mensagens = new[]
        {
            CriarMensagem("topico-a", 1, 2),
            CriarMensagem("topico-a", 0, 3),
            CriarMensagem("topico-a", 1, 1),
            CriarMensagem("topico-b", 0, 1)
        };

        var evento = MontadorKafkaEvent.Montar(mensagens, "kafka:9092");

        evento.Records.Keys.Order(StringComparer.Ordinal).ShouldBe(["topico-a-0", "topico-a-1", "topico-b-0"]);
        evento.Records["topico-a-1"].Select(registro => registro.Offset).ShouldBe([1L, 2L]);
    }

    // Spec 03 — cobre RN-14
    [Fact]
    public void Deve_preencher_campos_do_evento_Quando_evento_e_montado()
    {
        var timestamp = DateTimeOffset.FromUnixTimeMilliseconds(1_800_000_000_123);
        var mensagem = new MensagemConsumida("topico", 2, 15, timestamp, null, [1, 2, 3]);

        var evento = MontadorKafkaEvent.Montar([mensagem], "kafka:9092");
        var registro = evento.Records["topico-2"].Single();

        evento.EventSource.ShouldBe("SelfManagedKafka");
        evento.BootstrapServers.ShouldBe("kafka:9092");
        registro.Topic.ShouldBe("topico");
        registro.Partition.ShouldBe(2);
        registro.Offset.ShouldBe(15);
        registro.Timestamp.ShouldBe(timestamp.ToUnixTimeMilliseconds());
        registro.TimestampType.ShouldBe("CREATE_TIME");
        registro.Headers.ShouldBeEmpty();
    }

    // Spec 03 — cobre RN-14
    [Fact]
    public void Deve_codificar_chave_e_valor_em_base64_Quando_evento_e_serializado()
    {
        var mensagem = new MensagemConsumida(
            "topico",
            0,
            1,
            DateTimeOffset.FromUnixTimeMilliseconds(1_800_000_000_000),
            Encoding.UTF8.GetBytes("PROP-2026-001"),
            Encoding.UTF8.GetBytes("""{"documentoCpf":"12345678901"}"""));

        var json = MontadorKafkaEvent.Serializar(MontadorKafkaEvent.Montar([mensagem], "kafka:9092"));
        using var documento = JsonDocument.Parse(json);
        var registro = documento.RootElement.GetProperty("Records").GetProperty("topico-0")[0];

        registro.GetProperty("Key").GetString().ShouldBe(Convert.ToBase64String(Encoding.UTF8.GetBytes("PROP-2026-001")));
        registro.GetProperty("Value").GetString().ShouldBe(Convert.ToBase64String(Encoding.UTF8.GetBytes("""{"documentoCpf":"12345678901"}""")));
        registro.GetProperty("Headers").GetArrayLength().ShouldBe(0);
    }

    // Spec 03 — cobre RN-14, CA-07
    [Fact]
    public void Deve_ser_lido_pelo_serializador_da_Lambda_Quando_evento_e_serializado()
    {
        var valor = Encoding.UTF8.GetBytes("""{"idProposta":"PROP-2026-001"}""");
        var mensagem = new MensagemConsumida(
            "topico",
            2,
            14,
            DateTimeOffset.FromUnixTimeMilliseconds(1_800_000_000_000),
            Encoding.UTF8.GetBytes("PROP-2026-001"),
            valor);
        var json = MontadorKafkaEvent.Serializar(MontadorKafkaEvent.Montar([mensagem], "kafka:9092"));
        using var entrada = new MemoryStream(Encoding.UTF8.GetBytes(json));

        var evento = new DefaultLambdaJsonSerializer().Deserialize<KafkaEvent>(entrada);
        var registro = evento.Records["topico-2"].Single();

        registro.Topic.ShouldBe("topico");
        registro.Partition.ShouldBe(2);
        registro.Offset.ShouldBe(14);
        registro.Value.ToArray().ShouldBe(valor);
    }

    // Spec 03 — cobre EC-18
    [Fact]
    public void Deve_aceitar_chave_nula_Quando_mensagem_nao_tem_chave()
    {
        var mensagem = new MensagemConsumida("topico", 0, 1, DateTimeOffset.FromUnixTimeMilliseconds(1_800_000_000_000), null, [1]);

        var evento = MontadorKafkaEvent.Montar([mensagem], "kafka:9092");

        evento.Records["topico-0"].Single().Key.ShouldBeNull();
    }

    private static MensagemConsumida CriarMensagem(string topico, int particao, long offset)
    {
        return new MensagemConsumida(topico, particao, offset, DateTimeOffset.FromUnixTimeMilliseconds(1_800_000_000_000), null, [1]);
    }
}
