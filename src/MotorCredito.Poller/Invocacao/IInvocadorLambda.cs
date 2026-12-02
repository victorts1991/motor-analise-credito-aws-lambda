namespace MotorCredito.Poller.Invocacao;

public interface IInvocadorLambda
{
    Task<ResultadoInvocacao> InvocarAsync(string funcao, string payload, CancellationToken cancellationToken);
}
