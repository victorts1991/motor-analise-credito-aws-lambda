using MotorCredito.Dominio.Observabilidade;
using Shouldly;
using System.Reflection;
using System.Text.RegularExpressions;

namespace MotorCredito.Dominio.Tests.Observabilidade;

public sealed class EventosLogTests
{
    // Spec 05 - cobre RN-07
    [Fact]
    public void Deve_seguir_o_formato_do_catalogo_Quando_constante_de_EventosLog_e_lida()
    {
        var constantes = typeof(EventosLog)
            .GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(campo => campo.IsLiteral)
            .Select(campo => campo.GetRawConstantValue()?.ToString())
            .OfType<string>()
            .ToArray();

        constantes.ShouldBe([
            "registro.recebido",
            "lote.processado",
            "score.calculado",
            "score.recusado"
        ]);
        constantes.All(valor => Regex.IsMatch(valor, @"^[a-z]+(\.[a-z]+)+$")).ShouldBeTrue();
    }
}
