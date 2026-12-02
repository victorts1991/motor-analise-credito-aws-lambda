using Amazon.Lambda;
using Amazon.Lambda.Model;
using Amazon.Runtime;

namespace MotorCredito.Poller.Invocacao;

public sealed class InvocadorLambda : IInvocadorLambda
{
    private readonly IAmazonLambda _cliente;

    public InvocadorLambda(IAmazonLambda cliente)
    {
        _cliente = cliente;
    }

    public async Task<ResultadoInvocacao> InvocarAsync(string funcao, string payload, CancellationToken cancellationToken)
    {
        try
        {
            var resposta = await _cliente.InvokeAsync(
                new InvokeRequest
                {
                    FunctionName = funcao,
                    InvocationType = InvocationType.RequestResponse,
                    Payload = payload
                },
                cancellationToken);

            if (!string.IsNullOrWhiteSpace(resposta.FunctionError))
            {
                return new ResultadoInvocacao(false, "FunctionError");
            }

            if (resposta.StatusCode != 200)
            {
                return new ResultadoInvocacao(false, $"HTTP {resposta.StatusCode}");
            }

            return new ResultadoInvocacao(true, string.Empty);
        }
        catch (AmazonServiceException excecao)
        {
            return new ResultadoInvocacao(false, excecao.GetType().Name);
        }
        catch (AmazonClientException excecao)
        {
            return new ResultadoInvocacao(false, excecao.GetType().Name);
        }
        catch (HttpRequestException excecao)
        {
            return new ResultadoInvocacao(false, excecao.GetType().Name);
        }
        catch (TaskCanceledException excecao) when (!cancellationToken.IsCancellationRequested)
        {
            return new ResultadoInvocacao(false, excecao.GetType().Name);
        }
    }
}
