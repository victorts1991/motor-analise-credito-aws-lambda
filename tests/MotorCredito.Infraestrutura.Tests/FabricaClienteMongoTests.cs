using MotorCredito.Infraestrutura.Mongo;
using Shouldly;

namespace MotorCredito.Infraestrutura.Tests;

public sealed class FabricaClienteMongoTests
{
    // Spec 04 - cobre RN-13, CA-07
    [Fact]
    public void Deve_aplicar_pool_e_timeouts_Quando_configuracoes_sao_criadas()
    {
        var configuracoes = FabricaClienteMongo.CriarConfiguracoes("mongodb://localhost:27017");

        configuracoes.MaxConnectionPoolSize.ShouldBe(5);
        configuracoes.ServerSelectionTimeout.ShouldBe(TimeSpan.FromSeconds(5));
        configuracoes.ConnectTimeout.ShouldBe(TimeSpan.FromSeconds(5));
    }

    // Spec 04 - cobre RN-12
    [Fact]
    public void Deve_manter_retentativas_do_driver_Quando_configuracoes_sao_criadas()
    {
        var configuracoes = FabricaClienteMongo.CriarConfiguracoes("mongodb://localhost:27017");

        configuracoes.RetryWrites.ShouldBeTrue();
        configuracoes.RetryReads.ShouldBeTrue();
    }
}
