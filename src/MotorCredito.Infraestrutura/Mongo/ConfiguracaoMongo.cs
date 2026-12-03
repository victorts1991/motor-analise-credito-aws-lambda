namespace MotorCredito.Infraestrutura.Mongo;

public sealed record ConfiguracaoMongo(
    string Uri,
    string BancoDeDados,
    string ColecaoPropostas,
    string ColecaoAuditoria)
{
    public static ConfiguracaoMongo Ler(Func<string, string?> lerVariavel)
    {
        ArgumentNullException.ThrowIfNull(lerVariavel);

        var uri = Exigir("MONGODB_URI", lerVariavel);
        var banco = Exigir("MONGODB_DATABASE", lerVariavel);
        var propostas = Exigir("COLECAO_PROPOSTAS", lerVariavel);
        var auditoria = Exigir("COLECAO_AUDITORIA_PROPOSTAS", lerVariavel);
        return new ConfiguracaoMongo(uri, banco, propostas, auditoria);
    }

    private static string Exigir(string nome, Func<string, string?> lerVariavel)
    {
        var valor = lerVariavel(nome);
        if (string.IsNullOrWhiteSpace(valor))
            throw new InvalidOperationException($"Variavel obrigatoria ausente: {nome}");
        return valor;
    }
}
