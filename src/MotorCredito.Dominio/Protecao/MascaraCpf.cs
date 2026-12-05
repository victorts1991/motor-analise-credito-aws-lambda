namespace MotorCredito.Dominio.Protecao;

public static class MascaraCpf
{
    public const string MascaraFixa = "***.***.***-**";

    public static string Mascarar(string? cpf)
    {
        if (cpf is null || cpf.Length != 11)
        {
            return MascaraFixa;
        }

        foreach (var caractere in cpf)
        {
            if (caractere is < '0' or > '9')
            {
                return MascaraFixa;
            }
        }

        return "***." + cpf[3..6] + "." + cpf[6..9] + "-**";
    }
}
