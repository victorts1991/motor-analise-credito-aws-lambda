using System.Text;
using System.Text.Json;
using MotorCredito.Dominio.Protecao;

namespace MotorCredito.Dominio.Observabilidade;

public sealed class RegistroLogJson : IRegistroLog
{
    private readonly string _servico;
    private readonly string _idRequisicao;
    private readonly Action<string> _escrever;
    private readonly TimeProvider _tempo;

    public RegistroLogJson(string servico, string idRequisicao, Action<string> escrever, TimeProvider tempo)
    {
        ArgumentNullException.ThrowIfNull(servico);
        ArgumentNullException.ThrowIfNull(idRequisicao);
        ArgumentNullException.ThrowIfNull(escrever);
        ArgumentNullException.ThrowIfNull(tempo);

        _servico = servico;
        _idRequisicao = idRequisicao;
        _escrever = escrever;
        _tempo = tempo;
    }

    public void Informacao(string evento, string mensagem, CamposLog? campos = null)
    {
        Escrever(NivelLog.Informacao, evento, mensagem, null, campos);
    }

    public void Aviso(string evento, string mensagem, CamposLog? campos = null)
    {
        Escrever(NivelLog.Aviso, evento, mensagem, null, campos);
    }

    public void Erro(string evento, string mensagem, Exception? excecao = null, CamposLog? campos = null)
    {
        Escrever(NivelLog.Erro, evento, mensagem, excecao, campos);
    }

    private void Escrever(NivelLog nivel, string evento, string mensagem, Exception? excecao, CamposLog? campos)
    {
        ArgumentNullException.ThrowIfNull(evento);
        ArgumentNullException.ThrowIfNull(mensagem);

        using var memoria = new MemoryStream();
        using (var escritor = new Utf8JsonWriter(memoria))
        {
            escritor.WriteStartObject();
            escritor.WriteString("dataHora", _tempo.GetUtcNow().ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", System.Globalization.CultureInfo.InvariantCulture));
            escritor.WriteString("nivel", nivel switch
            {
                NivelLog.Informacao => "INFO",
                NivelLog.Aviso => "WARN",
                NivelLog.Erro => "ERROR",
                _ => throw new ArgumentOutOfRangeException(nameof(nivel))
            });
            escritor.WriteString("servico", _servico);
            escritor.WriteString("evento", evento);
            escritor.WriteString("mensagem", SanitizadorTexto.Sanitizar(mensagem));
            escritor.WriteString("idRequisicao", _idRequisicao);

            if (campos is not null)
            {
                EscreverCampos(escritor, campos);
            }

            if (excecao is not null)
            {
                if (excecao.GetType().FullName is not null)
                {
                    escritor.WriteString("erroTipo", excecao.GetType().FullName);
                }
                escritor.WriteString("erroMensagem", SanitizadorTexto.Sanitizar(excecao.Message));
                escritor.WriteString("erroPilha", SanitizadorTexto.Sanitizar(excecao.ToString()));
            }

            escritor.WriteEndObject();
        }

        _escrever(Encoding.UTF8.GetString(memoria.ToArray()));
    }

    private static void EscreverCampos(Utf8JsonWriter escritor, CamposLog campos)
    {
        if (campos.IdProposta is not null) escritor.WriteString("idProposta", campos.IdProposta);
        if (campos.Topico is not null) escritor.WriteString("topico", campos.Topico);
        if (campos.Particao.HasValue) escritor.WriteNumber("particao", campos.Particao.Value);
        if (campos.Offset.HasValue) escritor.WriteNumber("offset", campos.Offset.Value);
        if (campos.Quantidade.HasValue) escritor.WriteNumber("quantidade", campos.Quantidade.Value);
        if (campos.Acao is not null) escritor.WriteString("acao", campos.Acao);
        if (campos.Decisao is not null) escritor.WriteString("decisao", campos.Decisao);
        if (campos.Status is not null) escritor.WriteString("status", campos.Status);
        if (campos.DuracaoMs.HasValue) escritor.WriteNumber("duracaoMs", campos.DuracaoMs.Value);
        if (campos.Motivo is not null) escritor.WriteString("motivo", SanitizadorTexto.Sanitizar(campos.Motivo));
    }
}
