using MotorCredito.Dominio.Observabilidade;
using Shouldly;
using System.Reflection;

namespace MotorCredito.Dominio.Tests.Observabilidade;

public sealed class CamposLogTests
{
    // Spec 05 - cobre RN-04
    [Fact]
    public void Deve_ter_apenas_os_campos_permitidos_Quando_CamposLog_e_inspecionado()
    {
        var propriedades = typeof(CamposLog)
            .GetProperties(BindingFlags.Instance | BindingFlags.Public)
            .Select(propriedade => propriedade.Name)
            .ToArray();

        propriedades.ShouldBe(new[]
        {
            "IdProposta",
            "Topico",
            "Particao",
            "Offset",
            "Quantidade",
            "Acao",
            "Decisao",
            "Status",
            "DuracaoMs",
            "Motivo"
        });
    }
}
