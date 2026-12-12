using Amazon.Lambda.Core;
using Amazon.Lambda.Serialization.SystemTextJson;
using System.Text.Json;
using MotorCredito.Dominio.Contratos;
using MotorCredito.Dominio.Erros;
using MotorCredito.Dominio.Observabilidade;
using MotorCredito.Dominio.Serializacao;
using MotorCredito.Dominio.Score;

[assembly: LambdaSerializer(typeof(DefaultLambdaJsonSerializer))]

namespace MotorCredito.Lambda.MotorRegrasScore;

public sealed class Function
{
    private readonly string _servico;
    private readonly TimeProvider _tempo;

    public Function()
        : this(ServicoLog.Ler(Environment.GetEnvironmentVariable), TimeProvider.System)
    {
    }

    public Function(string servico, TimeProvider tempo)
    {
        _servico = servico;
        _tempo = tempo;
    }

    public Stream FunctionHandler(Stream entrada, ILambdaContext contexto)
    {
        ArgumentNullException.ThrowIfNull(entrada);
        ArgumentNullException.ThrowIfNull(contexto);

        var inicio = _tempo.GetTimestamp();
        var registro = new RegistroLogJson(
            _servico,
            contexto.AwsRequestId,
            contexto.Logger.LogLine,
            _tempo);

        using var memoriaEntrada = new MemoryStream();
        entrada.CopyTo(memoriaEntrada);
        var leitura = LeitorDeContratos.LerAvaliacaoScoreRequest(memoriaEntrada.ToArray());
        if (!leitura.Valido)
        {
            var motivo = string.Join(
                "; ",
                leitura.Erros.Select(erro => $"{erro.Campo}: {erro.Motivo}"));
            registro.Erro(
                EventosLog.ScoreRecusado,
                "entrada do motor de score inválida",
                campos: new CamposLog { Motivo = motivo });
            throw new EntradaScoreInvalidaException(leitura.Erros);
        }

        var request = leitura.Valor
            ?? throw new InvalidOperationException("A leitura válida não contém o request do motor.");
        var resposta = MotorScore.Avaliar(request);
        var decisao = resposta.Decisao == MotorCredito.Dominio.Propostas.DecisaoCredito.Aprovada
            ? "APROVADA"
            : "REPROVADA";
        var duracaoMs = (long)_tempo.GetElapsedTime(inicio).TotalMilliseconds;
        registro.Informacao(
            EventosLog.ScoreCalculado,
            "score calculado",
            new CamposLog
            {
                IdProposta = resposta.IdProposta,
                Decisao = decisao,
                DuracaoMs = duracaoMs
            });

        var memoriaSaida = new MemoryStream();
        JsonSerializer.Serialize(
            memoriaSaida,
            resposta,
            MotorCreditoJsonContext.Default.AvaliacaoScoreResponse);
        memoriaSaida.Position = 0;
        return memoriaSaida;
    }
}
