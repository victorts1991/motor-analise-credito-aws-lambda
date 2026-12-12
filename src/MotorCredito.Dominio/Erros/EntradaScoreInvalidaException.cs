using MotorCredito.Dominio.Contratos;

namespace MotorCredito.Dominio.Erros;

public sealed class EntradaScoreInvalidaException : MotorCreditoException
{
    public EntradaScoreInvalidaException(IReadOnlyList<ErroValidacao> erros)
        : base($"Entrada do motor de score inválida: {Formatar(erros)}")
    {
        ArgumentNullException.ThrowIfNull(erros);
        Erros = erros;
    }

    public IReadOnlyList<ErroValidacao> Erros { get; }

    private static string Formatar(IReadOnlyList<ErroValidacao> erros)
    {
        ArgumentNullException.ThrowIfNull(erros);
        return string.Join("; ", erros.Select(erro => $"{erro.Campo} ({erro.Motivo})"));
    }
}
