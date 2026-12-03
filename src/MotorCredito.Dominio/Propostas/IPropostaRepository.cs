using MotorCredito.Dominio.Eventos;
using MotorCredito.Dominio.Score;

namespace MotorCredito.Dominio.Propostas;

public interface IPropostaRepository
{
    Task<Proposta> RegistrarRecebimentoAsync(PropostaRecebidaEvent evento, DateTimeOffset criadoEm, CancellationToken cancellationToken);
    Task<Proposta?> RegistrarDecisaoAsync(AvaliacaoScoreResponse resposta, DateTimeOffset avaliadoEm, CancellationToken cancellationToken);
    Task<bool> MarcarPublicadaAsync(string idProposta, DateTimeOffset publicadoEm, CancellationToken cancellationToken);
    Task<Proposta?> ObterAsync(string idProposta, CancellationToken cancellationToken);
}
