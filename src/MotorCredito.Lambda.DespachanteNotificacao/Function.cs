using Amazon.Lambda.Core;
using Amazon.Lambda.KafkaEvents;
using Amazon.Lambda.Serialization.SystemTextJson;
using MotorCredito.Dominio.Observabilidade;

[assembly: LambdaSerializer(typeof(DefaultLambdaJsonSerializer))]

namespace MotorCredito.Lambda.DespachanteNotificacao;

public sealed class Function
{
    private readonly string _servico;
    private readonly TimeProvider _tempo;

    public Function()
        : this(ServicoLog.Ler(Environment.GetEnvironmentVariable), TimeProvider.System)
    {
    }

    public Function(string servico, TimeProvider tempo)
    {
        ArgumentNullException.ThrowIfNull(servico);
        ArgumentNullException.ThrowIfNull(tempo);

        _servico = servico;
        _tempo = tempo;
    }

    public string FunctionHandler(KafkaEvent evento, ILambdaContext contexto)
    {
        var inicio = _tempo.GetTimestamp();
        var registroLog = new RegistroLogJson(
            _servico,
            contexto.AwsRequestId,
            contexto.Logger.LogLine,
            _tempo);
        var quantidadeRegistros = 0;

        if (evento.Records is not null)
        {
            foreach (var (_, registros) in evento.Records)
            {
                foreach (var registro in registros)
                {
                    registroLog.Informacao(
                        EventosLog.RegistroRecebido,
                        "registro recebido",
                        new CamposLog
                        {
                            Topico = registro.Topic,
                            Particao = registro.Partition,
                            Offset = registro.Offset
                        });
                    quantidadeRegistros++;
                }
            }
        }

        var resultado = $"despachante-notificacao: lote com {quantidadeRegistros} registro(s)";
        registroLog.Informacao(
            EventosLog.LoteProcessado,
            $"lote com {quantidadeRegistros} registro(s)",
            new CamposLog
            {
                Quantidade = quantidadeRegistros,
                DuracaoMs = (long)_tempo.GetElapsedTime(inicio).TotalMilliseconds
            });
        return resultado;
    }
}
