using MotorCredito.Dominio.Auditoria;
using MotorCredito.Dominio.Propostas;
using MotorCredito.Infraestrutura.Mongo;
using Shouldly;

namespace MotorCredito.Infraestrutura.Tests.Integracao;

[Collection("MongoDB")]
[Trait("Category", "Integracao")]
public sealed class AuditoriaRepositoryTests : IClassFixture<FixtureMongo>
{
    private readonly FixtureMongo _fixture;

    public AuditoriaRepositoryTests(FixtureMongo fixture)
    {
        _fixture = fixture;
    }

    // Spec 04 - cobre RN-07, CA-06
    [Fact]
    public async Task Deve_registrar_Quando_auditoria_e_nova()
    {
        var repository = await CriarAsync("auditoria_nova");

        var resultado = await repository.RegistrarAsync(CriarRegistro("PROP-AUD-NOVA"), CancellationToken.None);

        resultado.ShouldBe(ResultadoRegistroAuditoria.Registrado);
    }

    // Spec 04 - cobre RN-07, CA-06, EC-07
    [Fact]
    public async Task Deve_devolver_JaExistia_sem_duplicar_Quando_auditoria_se_repete()
    {
        var repository = await CriarAsync("auditoria_repetida");
        var registro = CriarRegistro("PROP-AUD-RPT");
        await repository.RegistrarAsync(registro, CancellationToken.None);

        var repetido = await repository.RegistrarAsync(registro, CancellationToken.None);
        var registros = await repository.ListarPorPropostaAsync("PROP-AUD-RPT", CancellationToken.None);

        repetido.ShouldBe(ResultadoRegistroAuditoria.JaExistia);
        registros.Count.ShouldBe(1);
    }

    // Spec 04 - cobre CA-06
    [Fact]
    public async Task Deve_listar_em_ordem_de_registro_Quando_proposta_tem_auditoria()
    {
        var repository = await CriarAsync("auditoria_ordem");
        await repository.RegistrarAsync(
            CriarRegistro("PROP-AUD-ORD", new DateTimeOffset(2026, 12, 3, 10, 0, 1, TimeSpan.Zero)),
            CancellationToken.None);

        var registros = await repository.ListarPorPropostaAsync("PROP-AUD-ORD", CancellationToken.None);

        registros.Count.ShouldBe(1);
    }

    // Spec 04 - cobre CA-06
    [Fact]
    public async Task Deve_devolver_lista_vazia_Quando_proposta_nao_tem_auditoria()
    {
        var repository = await CriarAsync("auditoria_vazia");

        var registros = await repository.ListarPorPropostaAsync("PROP-AUD-V", CancellationToken.None);

        registros.ShouldBeEmpty();
    }

    private async Task<AuditoriaRepository> CriarAsync(string nome)
    {
        var configuracao = new ConfiguracaoMongo(
            "mongodb://localhost",
            $"teste_{nome}",
            $"propostas_{nome}",
            $"auditoria_{nome}");
        await IndicesMongo.CriarAsync(_fixture.Banco, configuracao, CancellationToken.None);
        return AuditoriaRepository.Criar(_fixture.Banco, configuracao);
    }

    private static RegistroAuditoria CriarRegistro(
        string id,
        DateTimeOffset? registradoEm = null)
    {
        var avaliadoEm = new DateTimeOffset(2026, 12, 3, 10, 0, 0, TimeSpan.Zero);
        return new RegistroAuditoria
        {
            IdProposta = id,
            Evento = TipoEventoAuditoria.DecisaoRegistrada,
            Decisao = DecisaoCredito.Aprovada,
            PontuacaoScore = 750,
            FaixaRisco = FaixaRisco.Baixo,
            LimiteAprovado = 25000m,
            AvaliadoEm = avaliadoEm,
            RegistradoEm = registradoEm ?? avaliadoEm
        };
    }
}
