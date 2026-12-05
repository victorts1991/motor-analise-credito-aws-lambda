namespace MotorCredito.Dominio.Observabilidade;

public static class ServicoLog
{
    public static string Ler(Func<string, string?> lerVariavel)
    {
        ArgumentNullException.ThrowIfNull(lerVariavel);

        const string nomeVariavel = "AWS_LAMBDA_FUNCTION_NAME";
        var servico = lerVariavel(nomeVariavel);
        if (string.IsNullOrEmpty(servico))
        {
            throw new InvalidOperationException($"Variável de ambiente obrigatória ausente: {nomeVariavel}");
        }

        return servico;
    }
}
