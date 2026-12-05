using MotorCredito.Dominio.Protecao;
using Shouldly;

namespace MotorCredito.Dominio.Tests.Protecao;

public sealed class SanitizadorTextoTests
{
    // Spec 05 - cobre RN-02, CA-03, EC-04
    [Theory]
    [InlineData("12345678901", "***.***.***-**")]
    [InlineData("123.456.789-01", "***.***.***-**")]
    [InlineData("CPF 12345678901 cliente", "CPF ***.***.***-** cliente")]
    [InlineData("12345678901 e 98765432100", "***.***.***-** e ***.***.***-**")]
    public void Deve_mascarar_cpf_Quando_texto_contem_cpf(string texto, string esperado)
    {
        var resultado = SanitizadorTexto.Sanitizar(texto);

        resultado.ShouldBe(esperado);
    }

    // Spec 05 - cobre RN-02, CA-03, EC-05
    [Theory]
    [InlineData("1234567890")]
    [InlineData("123456789012")]
    [InlineData("1234567890123")]
    [InlineData("texto sem numero")]
    public void Deve_manter_texto_Quando_sequencia_nao_tem_forma_de_cpf(string texto)
    {
        var resultado = SanitizadorTexto.Sanitizar(texto);

        resultado.ShouldBe(texto);
    }

    // Spec 05 - cobre RN-02
    [Fact]
    public void Deve_devolver_vazio_Quando_texto_e_nulo()
    {
        var resultado = SanitizadorTexto.Sanitizar(null);

        resultado.ShouldBe(string.Empty);
    }
}
