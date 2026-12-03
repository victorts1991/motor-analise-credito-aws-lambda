using MotorCredito.Dominio.Eventos;
using MotorCredito.Dominio.Propostas;
using MotorCredito.Dominio.Score;
using MotorCredito.Dominio.Auditoria;
using MotorCredito.Dominio.Tempo;
using MongoDB.Bson;
using MongoDB.Driver;
using MotorCredito.Infraestrutura.Mongo;
using MotorCredito.Infraestrutura.Mongo.Documentos;
using Shouldly;

namespace MotorCredito.Infraestrutura.Tests.Integracao;

[Collection("MongoDB")]
[Trait("Category", "Integracao")]
public sealed class PropostaRepositoryTests : IClassFixture<FixtureMongo>
{
    private readonly FixtureMongo _fixture;

    public PropostaRepositoryTests(FixtureMongo fixture)
    {
        _fixture = fixture;
    }

    // Spec 04 - cobre RN-04, CA-04
    [Fact]
    public async Task Deve_criar_proposta_em_processamento_Quando_recebimento_e_novo()
    {
        var configuracao = Configuracao("recebimento");
        await IndicesMongo.CriarAsync(_fixture.Banco, configuracao, CancellationToken.None);
        var repository = PropostaRepository.Criar(_fixture.Banco, configuracao);
        var evento = new PropostaRecebidaEvent("PROP-NEW", "12345678901", 25000m, 8000m);
        var agora = new DateTimeOffset(2026, 12, 3, 10, 0, 0, TimeSpan.Zero);

        var proposta = await repository.RegistrarRecebimentoAsync(evento, agora, CancellationToken.None);

        proposta.Status.ShouldBe(StatusProposta.EmProcessamento);
        proposta.IdProposta.ShouldBe("PROP-NEW");
    }

    // Spec 04 - cobre RN-04, EC-01
    [Fact]
    public async Task Deve_devolver_existente_sem_alterar_Quando_recebimento_se_repete()
    {
        var configuracao = Configuracao("repetido");
        await IndicesMongo.CriarAsync(_fixture.Banco, configuracao, CancellationToken.None);
        var repository = PropostaRepository.Criar(_fixture.Banco, configuracao);
        var agora = new DateTimeOffset(2026, 12, 3, 10, 0, 0, TimeSpan.Zero);
        var primeiro = new PropostaRecebidaEvent("PROP-RPT", "12345678901", 25000m, 8000m);

        await repository.RegistrarRecebimentoAsync(primeiro, agora, CancellationToken.None);
        var segunda = new PropostaRecebidaEvent("PROP-RPT", "12345678901", 30000m, 9000m);
        var existente = await repository.RegistrarRecebimentoAsync(segunda, agora.AddMinutes(1), CancellationToken.None);

        existente.ValorSolicitado.ShouldBe(25000m);
        existente.RendaMensal.ShouldBe(8000m);
    }

    // Spec 04 - cobre RN-04, EC-02
    [Fact]
    public async Task Deve_manter_um_unico_documento_Quando_recebimentos_sao_concorrentes()
    {
        var configuracao = Configuracao("concorrente");
        await IndicesMongo.CriarAsync(_fixture.Banco, configuracao, CancellationToken.None);
        var repository = PropostaRepository.Criar(_fixture.Banco, configuracao);
        var agora = new DateTimeOffset(2026, 12, 3, 10, 0, 0, TimeSpan.Zero);

        var tarefas = Enumerable.Range(1, 10).Select(numero =>
            repository.RegistrarRecebimentoAsync(
                new PropostaRecebidaEvent("PROP-CONC", "12345678901", 25000m + numero, 8000m),
                agora,
                CancellationToken.None)).ToArray();
        var propostas = await Task.WhenAll(tarefas);

        propostas.Select(item => item.IdProposta).Distinct().Count().ShouldBe(1);
        var colecao = _fixture.Banco.GetCollection<PropostaDocumento>(configuracao.ColecaoPropostas);
        (await colecao.CountDocumentsAsync(
            Builders<PropostaDocumento>.Filter.Eq(item => item.IdProposta, "PROP-CONC"))).ShouldBe(1);
    }

    // Spec 04 - cobre RN-05, CA-04
    [Theory]
    [InlineData(DecisaoCredito.Aprovada)]
    [InlineData(DecisaoCredito.Reprovada)]
    public async Task Deve_registrar_decisao_Quando_proposta_esta_em_processamento(DecisaoCredito decisao)
    {
        var nome = $"decisao_{decisao}";
        var configuracao = Configuracao(nome);
        await IndicesMongo.CriarAsync(_fixture.Banco, configuracao, CancellationToken.None);
        var repository = PropostaRepository.Criar(_fixture.Banco, configuracao);
        var recebido = new DateTimeOffset(2026, 12, 3, 10, 0, 0, TimeSpan.Zero);
        await repository.RegistrarRecebimentoAsync(
            new PropostaRecebidaEvent($"PROP-{decisao}", "12345678901", 25000m, 8000m),
            recebido,
            CancellationToken.None);
        var limite = decisao == DecisaoCredito.Aprovada ? 25000m : 0m;

        var proposta = await repository.RegistrarDecisaoAsync(
            new AvaliacaoScoreResponse($"PROP-{decisao}", decisao, 750, FaixaRisco.Baixo, limite),
            recebido.AddMinutes(1),
            CancellationToken.None);

        proposta.ShouldNotBeNull();
        proposta.Status.ShouldBe(decisao == DecisaoCredito.Aprovada
            ? StatusProposta.Aprovada
            : StatusProposta.Reprovada);
    }

    // Spec 04 - cobre RN-05, EC-03
    [Fact]
    public async Task Deve_devolver_null_sem_alterar_Quando_proposta_ja_tem_decisao()
    {
        var configuracao = Configuracao("ja_decidida");
        await IndicesMongo.CriarAsync(_fixture.Banco, configuracao, CancellationToken.None);
        var repository = PropostaRepository.Criar(_fixture.Banco, configuracao);
        var agora = new DateTimeOffset(2026, 12, 3, 10, 0, 0, TimeSpan.Zero);
        await repository.RegistrarRecebimentoAsync(
            new PropostaRecebidaEvent("PROP-JD", "12345678901", 25000m, 8000m),
            agora,
            CancellationToken.None);
        await repository.RegistrarDecisaoAsync(
            new AvaliacaoScoreResponse("PROP-JD", DecisaoCredito.Aprovada, 750, FaixaRisco.Baixo, 25000m),
            agora,
            CancellationToken.None);

        var resultado = await repository.RegistrarDecisaoAsync(
            new AvaliacaoScoreResponse("PROP-JD", DecisaoCredito.Reprovada, 200, FaixaRisco.Alto, 0m),
            agora.AddMinutes(1),
            CancellationToken.None);

        resultado.ShouldBeNull();
    }

    // Spec 04 - cobre RN-05, EC-04
    [Fact]
    public async Task Deve_devolver_null_Quando_decisao_e_de_proposta_inexistente()
    {
        var configuracao = Configuracao("inexistente");
        var repository = PropostaRepository.Criar(_fixture.Banco, configuracao);

        var resultado = await repository.RegistrarDecisaoAsync(
            new AvaliacaoScoreResponse("PROP-X", DecisaoCredito.Aprovada, 750, FaixaRisco.Baixo, 25000m),
            new DateTimeOffset(2026, 12, 3, 10, 0, 0, TimeSpan.Zero),
            CancellationToken.None);

        resultado.ShouldBeNull();
    }

    // Spec 04 - cobre RN-06, CA-04
    [Fact]
    public async Task Deve_marcar_publicacao_Quando_proposta_decidida_nao_tem_publicadoEm()
    {
        var repository = await CriarComDecisaoAsync("publicacao");
        var marcada = await repository.MarcarPublicadaAsync(
            "PROP-publicacao",
            new DateTimeOffset(2026, 12, 3, 10, 1, 0, TimeSpan.Zero),
            CancellationToken.None);

        marcada.ShouldBeTrue();
    }

    // Spec 04 - cobre RN-06, EC-05
    [Fact]
    public async Task Deve_manter_primeira_data_Quando_publicacao_e_marcada_duas_vezes()
    {
        var repository = await CriarComDecisaoAsync("dupla");
        var primeira = new DateTimeOffset(2026, 12, 3, 10, 1, 0, TimeSpan.Zero);
        await repository.MarcarPublicadaAsync("PROP-dupla", primeira, CancellationToken.None);

        var segunda = await repository.MarcarPublicadaAsync(
            "PROP-dupla",
            primeira.AddMinutes(5),
            CancellationToken.None);
        var proposta = await repository.ObterAsync("PROP-dupla", CancellationToken.None);

        segunda.ShouldBeFalse();
        proposta!.PublicadoEm.ShouldBe(primeira);
    }

    // Spec 04 - cobre RN-06, EC-06
    [Fact]
    public async Task Deve_nao_marcar_publicacao_Quando_proposta_esta_em_processamento()
    {
        var configuracao = Configuracao("sem_decisao");
        var repository = PropostaRepository.Criar(_fixture.Banco, configuracao);
        await repository.RegistrarRecebimentoAsync(
            new PropostaRecebidaEvent("PROP-SD", "12345678901", 25000m, 8000m),
            new DateTimeOffset(2026, 12, 3, 10, 0, 0, TimeSpan.Zero),
            CancellationToken.None);

        var marcada = await repository.MarcarPublicadaAsync(
            "PROP-SD",
            new DateTimeOffset(2026, 12, 3, 10, 1, 0, TimeSpan.Zero),
            CancellationToken.None);

        marcada.ShouldBeFalse();
    }

    // Spec 04 - cobre CA-04
    [Fact]
    public async Task Deve_devolver_proposta_Quando_ela_existe()
    {
        var repository = await CriarComDecisaoAsync("obter");

        var proposta = await repository.ObterAsync("PROP-obter", CancellationToken.None);

        proposta.ShouldNotBeNull();
    }

    // Spec 04 - cobre CA-04
    [Fact]
    public async Task Deve_devolver_null_Quando_proposta_nao_existe()
    {
        var configuracao = Configuracao("obter_vazio");
        var repository = PropostaRepository.Criar(_fixture.Banco, configuracao);

        var proposta = await repository.ObterAsync("PROP-NAO", CancellationToken.None);

        proposta.ShouldBeNull();
    }

    // Spec 04 - cobre RN-14, EC-12
    [Fact]
    public async Task Deve_gravar_data_truncada_em_milissegundos_Quando_data_tem_fracao_menor()
    {
        var repository = await CriarComDecisaoAsync("milissegundos");
        var data = new DateTimeOffset(2026, 12, 3, 10, 1, 0, 987, TimeSpan.Zero).AddTicks(1234);

        await repository.MarcarPublicadaAsync("PROP-milissegundos", data, CancellationToken.None);
        var proposta = await repository.ObterAsync("PROP-milissegundos", CancellationToken.None);

        proposta!.PublicadoEm!.Value.Millisecond.ShouldBe(987);
    }

    // Spec 04 - cobre RN-04, RN-05, RN-06, RN-08, CA-05
    [Fact]
    public async Task Deve_seguir_o_fluxo_completo_Quando_proposta_e_recebida_decidida_e_publicada()
    {
        var configuracao = Configuracao("fluxo");
        await IndicesMongo.CriarAsync(_fixture.Banco, configuracao, CancellationToken.None);
        var repository = PropostaRepository.Criar(_fixture.Banco, configuracao);
        var agora = new DateTimeOffset(2026, 12, 3, 10, 0, 0, TimeSpan.Zero);
        var proposta = await repository.RegistrarRecebimentoAsync(
            new PropostaRecebidaEvent("PROP-FLUXO", "12345678901", 25000m, 8000m),
            agora,
            CancellationToken.None);

        DecisorReprocessamento.Decidir(proposta).ShouldBe(AcaoReprocessamento.AvaliarEPublicar);
        await repository.RegistrarDecisaoAsync(
            new AvaliacaoScoreResponse("PROP-FLUXO", DecisaoCredito.Aprovada, 750, FaixaRisco.Baixo, 25000m),
            agora,
            CancellationToken.None);
        proposta = (await repository.ObterAsync("PROP-FLUXO", CancellationToken.None))!;
        DecisorReprocessamento.Decidir(proposta).ShouldBe(AcaoReprocessamento.SomentePublicar);
        await repository.MarcarPublicadaAsync("PROP-FLUXO", agora.AddMinutes(1), CancellationToken.None);
        proposta = (await repository.ObterAsync("PROP-FLUXO", CancellationToken.None))!;
        DecisorReprocessamento.Decidir(proposta).ShouldBe(AcaoReprocessamento.IgnorarDuplicata);
    }

    private async Task<PropostaRepository> CriarComDecisaoAsync(string nome)
    {
        var configuracao = Configuracao(nome);
        await IndicesMongo.CriarAsync(_fixture.Banco, configuracao, CancellationToken.None);
        var repository = PropostaRepository.Criar(_fixture.Banco, configuracao);
        var agora = new DateTimeOffset(2026, 12, 3, 10, 0, 0, TimeSpan.Zero);
        await repository.RegistrarRecebimentoAsync(
            new PropostaRecebidaEvent($"PROP-{nome}", "12345678901", 25000m, 8000m),
            agora,
            CancellationToken.None);
        await repository.RegistrarDecisaoAsync(
            new AvaliacaoScoreResponse($"PROP-{nome}", DecisaoCredito.Aprovada, 750, FaixaRisco.Baixo, 25000m),
            agora,
            CancellationToken.None);
        return repository;
    }

    private static ConfiguracaoMongo Configuracao(string banco)
    {
        return new ConfiguracaoMongo("mongodb://localhost", banco, $"propostas_{banco}", $"auditoria_{banco}");
    }
}
