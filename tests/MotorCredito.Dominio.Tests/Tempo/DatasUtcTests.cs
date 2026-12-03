using MotorCredito.Dominio.Tempo;
using Shouldly;

namespace MotorCredito.Dominio.Tests.Tempo;

public sealed class DatasUtcTests
{
    // Spec 04 - cobre RN-14, EC-12
    [Theory]
    [InlineData(-3)]
    [InlineData(0)]
    public void Deve_truncar_para_milissegundos_em_utc_Quando_data_e_truncada(int offsetHoras)
    {
        var offset = TimeSpan.FromHours(offsetHoras);
        var data = new DateTimeOffset(2026, 12, 3, 10, 0, 0, 987, offset).AddTicks(1234);

        var resultado = DatasUtc.TruncarParaMilissegundos(data);

        resultado.Offset.ShouldBe(TimeSpan.Zero);
        resultado.Millisecond.ShouldBe(987);
    }

    // Spec 04 - cobre RN-14, EC-11
    [Fact]
    public void Deve_lancar_ArgumentException_Quando_data_nao_e_utc()
    {
        var data = new DateTimeOffset(2026, 12, 3, 10, 0, 0, TimeSpan.FromHours(-3));

        Should.Throw<ArgumentException>(() => DatasUtc.ExigirUtc(data, "criadoEm"));
    }
}
