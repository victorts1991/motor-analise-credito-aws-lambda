using MotorCredito.Poller.Configuracao;

namespace MotorCredito.Poller.Registro;

public interface IRegistroPoller
{
    void ConsumidorIniciado(Mapeamento mapeamento);

    void LoteEntregue(string topico, int particao, long inicio, long fim, int mensagens, string funcao);

    void FalhaAoEntregarLote(string topico, int particao, long inicio, long fim, string funcao, string motivo);
}
