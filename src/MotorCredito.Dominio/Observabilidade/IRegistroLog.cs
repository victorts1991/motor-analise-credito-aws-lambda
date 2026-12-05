namespace MotorCredito.Dominio.Observabilidade;

public interface IRegistroLog
{
    void Informacao(string evento, string mensagem, CamposLog? campos = null);
    void Aviso(string evento, string mensagem, CamposLog? campos = null);
    void Erro(string evento, string mensagem, Exception? excecao = null, CamposLog? campos = null);
}
