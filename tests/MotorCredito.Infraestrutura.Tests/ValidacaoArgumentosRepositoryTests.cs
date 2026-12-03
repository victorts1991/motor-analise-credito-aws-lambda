using NSubstitute;
using MongoDB.Driver;
using MotorCredito.Dominio.Eventos;
using MotorCredito.Dominio.Score;
using MotorCredito.Dominio.Propostas;
using MotorCredito.Dominio.Auditoria;
using MotorCredito.Infraestrutura.Mongo;
using MotorCredito.Infraestrutura.Mongo.Documentos;
using Shouldly;

namespace MotorCredito.Infraestrutura.Tests;

public sealed class ValidacaoArgumentosRepositoryTests
{
    // Spec 04 - cobre RN-14, EC-11
    [Theory]
    [InlineData("RegistrarRecebimentoAsync")]
    [InlineData("RegistrarDecisaoAsync")]
    [InlineData("MarcarPublicadaAsync")]
    [InlineData("AuditoriaRepository.RegistrarAsync")]
    public async Task Deve_lancar_ArgumentException_sem_acessar_banco_Quando_data_nao_e_utc(string metodo)
    {
        var colecaoPropostas = Substitute.For<IMongoCollection<PropostaDocumento>>();
        var colecaoAuditoria = Substitute.For<IMongoCollection<RegistroAuditoriaDocumento>>();
        var repository = new PropostaRepository(colecaoPropostas);
        var auditoriaRepository = new AuditoriaRepository(colecaoAuditoria);
        var naoUtc = new DateTimeOffset(2026, 12, 3, 10, 0, 0, TimeSpan.FromHours(-3));
        var utc = new DateTimeOffset(2026, 12, 3, 10, 0, 0, TimeSpan.Zero);

        Func<Task> acao = metodo switch
        {
            "RegistrarRecebimentoAsync" => async () => await repository.RegistrarRecebimentoAsync(
                    new PropostaRecebidaEvent("PROP-1", "12345678901", 25000m, 8000m),
                    naoUtc,
                    CancellationToken.None),
            "RegistrarDecisaoAsync" => async () => await repository.RegistrarDecisaoAsync(
                    new AvaliacaoScoreResponse("PROP-1", DecisaoCredito.Aprovada, 750, FaixaRisco.Baixo, 25000m),
                    naoUtc,
                    CancellationToken.None),
            "MarcarPublicadaAsync" => async () => await repository.MarcarPublicadaAsync(
                    "PROP-1",
                    naoUtc,
                    CancellationToken.None),
            "AuditoriaRepository.RegistrarAsync" => async () => await auditoriaRepository.RegistrarAsync(
                new RegistroAuditoria
                {
                    IdProposta = "PROP-1",
                    Evento = TipoEventoAuditoria.DecisaoRegistrada,
                    Decisao = DecisaoCredito.Aprovada,
                    PontuacaoScore = 750,
                    FaixaRisco = FaixaRisco.Baixo,
                    LimiteAprovado = 25000m,
                    AvaliadoEm = naoUtc,
                    RegistradoEm = utc
                },
                CancellationToken.None),
            _ => throw new ArgumentOutOfRangeException(nameof(metodo))
        };

        await Should.ThrowAsync<ArgumentException>(acao);

        colecaoPropostas.ReceivedCalls().ShouldBeEmpty();
        colecaoAuditoria.ReceivedCalls().ShouldBeEmpty();
    }
}
