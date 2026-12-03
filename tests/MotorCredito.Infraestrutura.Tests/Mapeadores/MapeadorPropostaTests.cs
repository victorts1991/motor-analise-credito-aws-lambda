using MongoDB.Bson;
using MotorCredito.Dominio.Propostas;
using MotorCredito.Infraestrutura.Mongo.Documentos;
using Shouldly;

namespace MotorCredito.Infraestrutura.Tests.Mapeadores;

public sealed class MapeadorPropostaTests
{
    // Spec 04 - cobre RN-02, CA-02
    [Fact]
    public void Deve_gravar_tipos_bson_do_modelo_Quando_proposta_decidida_e_serializada()
    {
        var proposta = Criar();
        var documento = MapeadorProposta.ParaDocumento(proposta);

        var bson = documento.ToBsonDocument();

        bson["valorSolicitado"].IsDecimal128.ShouldBeTrue();
        bson["avaliadoEm"].IsBsonDateTime.ShouldBeTrue();
        bson["status"].IsString.ShouldBeTrue();
        bson["pontuacaoScore"].IsInt32.ShouldBeTrue();
        bson["faixaRisco"].IsString.ShouldBeTrue();
        bson["_id"].IsObjectId.ShouldBeTrue();
    }

    // Spec 04 - cobre RN-02, CA-02
    [Fact]
    public void Deve_omitir_campos_opcionais_Quando_proposta_esta_em_processamento()
    {
        var documento = MapeadorProposta.ParaDocumento(new Proposta
        {
            IdProposta = "PROP-1",
            DocumentoCpf = "12345678901",
            ValorSolicitado = 25000m,
            RendaMensal = 8000m,
            Status = StatusProposta.EmProcessamento,
            CriadoEm = Utc
        });

        var bson = documento.ToBsonDocument();

        bson.Contains("pontuacaoScore").ShouldBeFalse();
        bson.Contains("faixaRisco").ShouldBeFalse();
        bson.Contains("limiteAprovado").ShouldBeFalse();
        bson.Contains("avaliadoEm").ShouldBeFalse();
        bson.Contains("publicadoEm").ShouldBeFalse();
    }

    // Spec 04 - cobre RN-02
    [Theory]
    [InlineData(StatusProposta.EmProcessamento)]
    [InlineData(StatusProposta.Aprovada)]
    public void Deve_preservar_valores_Quando_proposta_faz_ida_e_volta(StatusProposta status)
    {
        var proposta = status == StatusProposta.EmProcessamento
            ? new Proposta
            {
                IdProposta = "PROP-1",
                DocumentoCpf = "12345678901",
                ValorSolicitado = 25000m,
                RendaMensal = 8000m,
                Status = status,
                CriadoEm = Utc
            }
            : Criar();

        var volta = MapeadorProposta.ParaEntidade(MapeadorProposta.ParaDocumento(proposta));

        volta.ShouldBe(proposta);
    }

    // Spec 04 - cobre RN-02, EC-08
    [Fact]
    public void Deve_ignorar_campo_desconhecido_Quando_documento_tem_campo_a_mais()
    {
        var bson = MapeadorProposta.ParaDocumento(Criar()).ToBsonDocument();
        bson["campoNovo"] = "ignorado";

        var deserializado = MongoDB.Bson.Serialization.BsonSerializer.Deserialize<PropostaDocumento>(bson);

        deserializado.IdProposta.ShouldBe("PROP-1");
    }

    private static DateTimeOffset Utc => new(2026, 12, 3, 10, 0, 0, TimeSpan.Zero);

    private static Proposta Criar()
    {
        return new Proposta
        {
            IdProposta = "PROP-1",
            DocumentoCpf = "12345678901",
            ValorSolicitado = 25000m,
            RendaMensal = 8000m,
            Status = StatusProposta.Aprovada,
            CriadoEm = Utc,
            PontuacaoScore = 750,
            FaixaRisco = FaixaRisco.Baixo,
            LimiteAprovado = 25000m,
            AvaliadoEm = Utc,
            PublicadoEm = Utc
        };
    }
}
