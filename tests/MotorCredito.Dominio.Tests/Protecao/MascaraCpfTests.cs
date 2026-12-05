using MotorCredito.Dominio.Protecao;
using Shouldly;

namespace MotorCredito.Dominio.Tests.Protecao;

public sealed class MascaraCpfTests
{
    // Spec 05 - cobre RN-01, CA-02
    [Theory]
    [InlineData("12345678901", "***.456.789-**")]
    [InlineData("00000000000", "***.000.000-**")]
    public void Deve_mostrar_so_digitos_do_meio_Quando_cpf_tem_onze_digitos(string cpf, string esperado)
    {
        var resultado = MascaraCpf.Mascarar(cpf);

        resultado.ShouldBe(esperado);
    }

    // Spec 05 - cobre RN-01, CA-02, EC-01, EC-02, EC-03
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("1234567890")]
    [InlineData("123456789012")]
    [InlineData("123.456.789-01")]
    [InlineData("1234567890A")]
    [InlineData("1234567890 ")]
    [InlineData("١٢٣٤٥٦٧٨٩٠١")]
    public void Deve_devolver_mascara_fixa_Quando_cpf_e_invalido(string? cpf)
    {
        var resultado = MascaraCpf.Mascarar(cpf);

        resultado.ShouldBe(MascaraCpf.MascaraFixa);
    }
}
