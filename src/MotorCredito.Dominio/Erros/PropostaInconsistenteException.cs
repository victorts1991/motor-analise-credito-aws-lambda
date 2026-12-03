namespace MotorCredito.Dominio.Erros;

public sealed class PropostaInconsistenteException : MotorCreditoException
{
    public PropostaInconsistenteException(string idProposta, string invariante)
        : base($"Proposta {idProposta} inconsistente: {invariante}")
    {
        IdProposta = idProposta;
        Invariante = invariante;
    }

    public string IdProposta { get; }
    public string Invariante { get; }
}
