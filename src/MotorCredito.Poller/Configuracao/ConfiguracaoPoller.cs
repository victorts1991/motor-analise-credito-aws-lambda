using System.Globalization;

namespace MotorCredito.Poller.Configuracao;

public sealed record ConfiguracaoPoller(
    string KafkaBootstrapServers,
    string TopicoPropostasRecebidas,
    string TopicoPropostasAvaliadas,
    string FuncaoProcessadorProposta,
    string FuncaoDespachanteNotificacao,
    string AwsDefaultRegion,
    string AwsAccessKeyId,
    string AwsSecretAccessKey,
    string LambdaEndpoint,
    string GrupoProcessadorProposta,
    string GrupoDespachanteNotificacao,
    int TamanhoLote,
    int JanelaLoteMs,
    int EsperaNovaTentativaMs)
{
    public IReadOnlyList<Mapeamento> Mapeamentos =>
    [
        new(TopicoPropostasRecebidas, FuncaoProcessadorProposta, GrupoProcessadorProposta),
        new(TopicoPropostasAvaliadas, FuncaoDespachanteNotificacao, GrupoDespachanteNotificacao)
    ];

    public static ConfiguracaoPoller Ler(Func<string, string?> lerVariavel)
    {
        ArgumentNullException.ThrowIfNull(lerVariavel);

        return new ConfiguracaoPoller(
            LerObrigatoria(lerVariavel, "KAFKA_BOOTSTRAP_SERVERS"),
            LerObrigatoria(lerVariavel, "TOPICO_PROPOSTAS_RECEBIDAS"),
            LerObrigatoria(lerVariavel, "TOPICO_PROPOSTAS_AVALIADAS"),
            LerObrigatoria(lerVariavel, "FUNCAO_PROCESSADOR_PROPOSTA"),
            LerObrigatoria(lerVariavel, "FUNCAO_DESPACHANTE_NOTIFICACAO"),
            LerObrigatoria(lerVariavel, "AWS_DEFAULT_REGION"),
            LerObrigatoria(lerVariavel, "AWS_ACCESS_KEY_ID"),
            LerObrigatoria(lerVariavel, "AWS_SECRET_ACCESS_KEY"),
            LerObrigatoria(lerVariavel, "POLLER_LAMBDA_ENDPOINT"),
            LerObrigatoria(lerVariavel, "POLLER_GRUPO_PROCESSADOR_PROPOSTA"),
            LerObrigatoria(lerVariavel, "POLLER_GRUPO_DESPACHANTE_NOTIFICACAO"),
            LerInteiroPositivo(lerVariavel, "POLLER_TAMANHO_LOTE"),
            LerInteiroPositivo(lerVariavel, "POLLER_JANELA_LOTE_MS"),
            LerInteiroPositivo(lerVariavel, "POLLER_ESPERA_NOVA_TENTATIVA_MS"));
    }

    private static string LerObrigatoria(Func<string, string?> lerVariavel, string nome)
    {
        var valor = lerVariavel(nome);
        if (string.IsNullOrWhiteSpace(valor))
        {
            throw new InvalidOperationException($"A variável obrigatória {nome} está ausente ou vazia.");
        }

        return valor;
    }

    private static int LerInteiroPositivo(Func<string, string?> lerVariavel, string nome)
    {
        var valor = LerObrigatoria(lerVariavel, nome);
        if (!int.TryParse(valor, NumberStyles.Integer, CultureInfo.InvariantCulture, out var numero) || numero <= 0)
        {
            throw new InvalidOperationException($"A variável {nome} precisa ser um inteiro maior que zero.");
        }

        return numero;
    }
}
