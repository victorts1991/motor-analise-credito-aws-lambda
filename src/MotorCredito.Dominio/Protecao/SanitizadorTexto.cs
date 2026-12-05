using System.Text.RegularExpressions;

namespace MotorCredito.Dominio.Protecao;

public static partial class SanitizadorTexto
{
    [GeneratedRegex(@"(?<![0-9])[0-9]{3}\.?[0-9]{3}\.?[0-9]{3}-?[0-9]{2}(?![0-9])")]
    private static partial Regex RegexCpf();

    public static string Sanitizar(string? texto)
    {
        if (texto is null)
        {
            return string.Empty;
        }

        return RegexCpf().Replace(texto, MascaraCpf.MascaraFixa);
    }
}
