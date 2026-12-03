namespace MotorCredito.Dominio.Erros;

public abstract class MotorCreditoException : Exception
{
    protected MotorCreditoException(string mensagem) : base(mensagem)
    {
    }

    protected MotorCreditoException(string mensagem, Exception interna) : base(mensagem, interna)
    {
    }
}
