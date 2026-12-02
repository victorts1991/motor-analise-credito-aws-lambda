using MotorCredito.Poller.Configuracao;

namespace MotorCredito.Poller.Registro;

public sealed class RegistroPollerConsole : IRegistroPoller
{
    public void ConsumidorIniciado(Mapeamento mapeamento)
    {
        Console.WriteLine($"poller: consumidor iniciado (topico={mapeamento.Topico}, funcao={mapeamento.Funcao}, grupo={mapeamento.GrupoConsumidores})");
    }

    public void LoteEntregue(string topico, int particao, long inicio, long fim, int mensagens, string funcao)
    {
        Console.WriteLine($"poller: lote entregue (topico={topico}, particao={particao}, offsets={inicio}-{fim}, mensagens={mensagens}, funcao={funcao})");
    }

    public void FalhaAoEntregarLote(string topico, int particao, long inicio, long fim, string funcao, string motivo)
    {
        Console.WriteLine($"poller: falha ao entregar lote (topico={topico}, particao={particao}, offsets={inicio}-{fim}, funcao={funcao}, motivo={motivo})");
    }
}
