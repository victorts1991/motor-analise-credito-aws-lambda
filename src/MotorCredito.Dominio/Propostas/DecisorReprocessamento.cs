namespace MotorCredito.Dominio.Propostas;

public static class DecisorReprocessamento
{
    public static AcaoReprocessamento Decidir(Proposta proposta)
    {
        ArgumentNullException.ThrowIfNull(proposta);
        TransicoesProposta.VerificarConsistencia(proposta);

        if (proposta.Status == StatusProposta.EmProcessamento)
            return AcaoReprocessamento.AvaliarEPublicar;

        return proposta.PublicadoEm is null
            ? AcaoReprocessamento.SomentePublicar
            : AcaoReprocessamento.IgnorarDuplicata;
    }
}
