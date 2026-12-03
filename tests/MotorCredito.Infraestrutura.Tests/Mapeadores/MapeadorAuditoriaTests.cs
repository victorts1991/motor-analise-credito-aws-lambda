using MongoDB.Bson;
using MotorCredito.Dominio.Auditoria;
using MotorCredito.Dominio.Propostas;
using MotorCredito.Infraestrutura.Mongo.Documentos;
using Shouldly;

namespace MotorCredito.Infraestrutura.Tests.Mapeadores;

public sealed class MapeadorAuditoriaTests
{
    // Spec 04 - cobre RN-02, CA-02
    [Fact]
    public void Deve_preservar_valores_e_tipos_bson_Quando_auditoria_faz_ida_e_volta()
    {
        var utc = new DateTimeOffset(2026, 12, 3, 10, 0, 0, TimeSpan.Zero);
        var registro = new RegistroAuditoria
        {
            IdProposta = "PROP-1",
            Evento = TipoEventoAuditoria.DecisaoRegistrada,
            Decisao = DecisaoCredito.Aprovada,
            PontuacaoScore = 750,
            FaixaRisco = FaixaRisco.Baixo,
            LimiteAprovado = 25000m,
            AvaliadoEm = utc,
            RegistradoEm = utc
        };

        var documento = MapeadorAuditoria.ParaDocumento(registro);
        var volta = MapeadorAuditoria.ParaEntidade(documento);
        var bson = documento.ToBsonDocument();

        volta.ShouldBe(registro);
        bson["limiteAprovado"].IsDecimal128.ShouldBeTrue();
        bson["pontuacaoScore"].IsInt32.ShouldBeTrue();
        bson["avaliadoEm"].IsBsonDateTime.ShouldBeTrue();
        bson["_id"].IsObjectId.ShouldBeTrue();
    }
}
