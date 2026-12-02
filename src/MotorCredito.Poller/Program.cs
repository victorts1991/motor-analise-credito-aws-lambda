using System.Runtime.InteropServices;
using Amazon.Lambda;
using Amazon.Runtime;
using Confluent.Kafka;
using MotorCredito.Poller.Configuracao;
using MotorCredito.Poller.Consumo;
using MotorCredito.Poller.Invocacao;
using MotorCredito.Poller.Registro;

namespace MotorCredito.Poller;

internal static class Program
{
    public static async Task<int> Main()
    {
        var configuracao = ConfiguracaoPoller.Ler(Environment.GetEnvironmentVariable);
        var lambdaConfiguracao = new AmazonLambdaConfig
        {
            ServiceURL = configuracao.LambdaEndpoint,
            AuthenticationRegion = configuracao.AwsDefaultRegion,
            Timeout = TimeSpan.FromSeconds(90)
        };

        var credenciais = new BasicAWSCredentials(configuracao.AwsAccessKeyId, configuracao.AwsSecretAccessKey);
        using var clienteLambda = new AmazonLambdaClient(credenciais, lambdaConfiguracao);
        using var cancelamento = new CancellationTokenSource();
        using var sigint = RegistrarSinal(PosixSignal.SIGINT, cancelamento);
        using var sigterm = RegistrarSinal(PosixSignal.SIGTERM, cancelamento);

        var invocador = new InvocadorLambda(clienteLambda);
        var registro = new RegistroPollerConsole();
        var consumidores = configuracao.Mapeamentos
            .Select(mapeamento =>
            {
                var clienteKafka = CriarConsumidor(configuracao, mapeamento);
                return new ConsumidorTopico(clienteKafka, invocador, registro, mapeamento, configuracao);
            })
            .ToArray();

        await Task.WhenAll(consumidores.Select(
            consumidor => Task.Run(() => consumidor.ExecutarAsync(cancelamento.Token))));
        return 0;
    }

    private static IConsumer<byte[]?, byte[]?> CriarConsumidor(ConfiguracaoPoller configuracao, Mapeamento mapeamento)
    {
        var opcoes = new ConsumerConfig
        {
            BootstrapServers = configuracao.KafkaBootstrapServers,
            GroupId = mapeamento.GrupoConsumidores,
            AutoOffsetReset = AutoOffsetReset.Earliest,
            EnableAutoCommit = false,
            EnableAutoOffsetStore = false
        };

        return new ConsumerBuilder<byte[]?, byte[]?>(opcoes)
            .SetKeyDeserializer(Deserializers.ByteArray)
            .SetValueDeserializer(Deserializers.ByteArray)
            .Build();
    }

    private static PosixSignalRegistration RegistrarSinal(PosixSignal sinal, CancellationTokenSource cancelamento)
    {
        return PosixSignalRegistration.Create(sinal, contexto =>
        {
            contexto.Cancel = true;
            cancelamento.Cancel();
        });
    }
}
