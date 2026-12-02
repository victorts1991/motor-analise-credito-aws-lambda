using Amazon.Lambda.Core;
using Amazon.Lambda.KafkaEvents;
using Amazon.Lambda.Serialization.SystemTextJson;

[assembly: LambdaSerializer(typeof(DefaultLambdaJsonSerializer))]

namespace MotorCredito.Lambda.DespachanteNotificacao;

public sealed class Function
{
    public Function()
    {
    }

    public string FunctionHandler(KafkaEvent evento, ILambdaContext contexto)
    {
        var quantidadeRegistros = 0;

        if (evento.Records is not null)
        {
            foreach (var (_, registros) in evento.Records)
            {
                foreach (var registro in registros)
                {
                    contexto.Logger.LogInformation(
                        $"despachante-notificacao: registro recebido (topico={registro.Topic}, particao={registro.Partition}, offset={registro.Offset})");
                    quantidadeRegistros++;
                }
            }
        }

        var resultado = $"despachante-notificacao: lote com {quantidadeRegistros} registro(s)";
        contexto.Logger.LogInformation(resultado);
        return resultado;
    }
}
