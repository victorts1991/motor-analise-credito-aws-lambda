using MotorCredito.Dominio.Contratos;
using MotorCredito.Dominio.Score;
using Shouldly;

namespace MotorCredito.Dominio.Tests.Contratos;

public sealed class ValidadorAvaliacaoScoreRequestTests
{
    // Spec 06 - cobre RN-09
    [Fact]
    public void Deve_nao_ter_erros_Quando_request_e_valido()
    {
        var request = new AvaliacaoScoreRequest("PROP-2026-001", 25000m, 8000m);

        var erros = ValidadorAvaliacaoScoreRequest.Validar(request);

        erros.ShouldBeEmpty();
    }

    // Spec 06 - cobre RN-09
    [Theory]
    [MemberData(nameof(CasosInvalidos))]
    public void Deve_devolver_erro_do_campo_Quando_campo_viola_regra(
        AvaliacaoScoreRequest request,
        string campo,
        string motivo)
    {
        var erros = ValidadorAvaliacaoScoreRequest.Validar(request);

        erros.Count.ShouldBe(1);
        erros[0].ShouldBe(new ErroValidacao(campo, motivo));
    }

    // Spec 06 - cobre RN-09
    [Fact]
    public void Deve_devolver_todos_os_erros_na_ordem_dos_campos_Quando_ha_varios_erros()
    {
        var request = new AvaliacaoScoreRequest("", 0m, 0m);

        var erros = ValidadorAvaliacaoScoreRequest.Validar(request);

        erros.Select(erro => erro.Campo).ShouldBe(["idProposta", "valorSolicitado", "rendaMensal"]);
    }

    public static TheoryData<AvaliacaoScoreRequest, string, string> CasosInvalidos => new()
    {
        { new AvaliacaoScoreRequest("", 25000m, 8000m), "idProposta", "formato inválido" },
        { new AvaliacaoScoreRequest("PROP 1", 25000m, 8000m), "idProposta", "formato inválido" },
        { new AvaliacaoScoreRequest("PROP-1", 0m, 8000m), "valorSolicitado", "deve ser maior que zero" },
        { new AvaliacaoScoreRequest("PROP-1", -1m, 8000m), "valorSolicitado", "deve ser maior que zero" },
        { new AvaliacaoScoreRequest("PROP-1", 25000.001m, 8000m), "valorSolicitado", "deve ter no máximo duas casas decimais" },
        { new AvaliacaoScoreRequest("PROP-1", 25000m, 0m), "rendaMensal", "deve ser maior que zero" },
        { new AvaliacaoScoreRequest("PROP-1", 25000m, 8000.001m), "rendaMensal", "deve ter no máximo duas casas decimais" }
    };
}
