namespace MotorCredito.Dominio.Auditoria;

public interface IAuditoriaRepository
{
    Task<ResultadoRegistroAuditoria> RegistrarAsync(RegistroAuditoria registro, CancellationToken cancellationToken);
    Task<IReadOnlyList<RegistroAuditoria>> ListarPorPropostaAsync(string idProposta, CancellationToken cancellationToken);
}
