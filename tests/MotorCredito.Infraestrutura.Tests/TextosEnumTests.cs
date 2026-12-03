using System.Text.Json;
using MotorCredito.Dominio.Auditoria;
using MotorCredito.Dominio.Erros;
using MotorCredito.Dominio.Propostas;
using MotorCredito.Dominio.Serializacao;
using MotorCredito.Infraestrutura.Mongo.Documentos;
using Shouldly;

namespace MotorCredito.Infraestrutura.Tests;

public sealed class TextosEnumTests
{
    // Spec 04 - cobre RN-02
    [Theory]
    [InlineData(StatusProposta.EmProcessamento, "EM_PROCESSAMENTO")]
    [InlineData(StatusProposta.Aprovada, "APROVADA")]
    [InlineData(StatusProposta.Reprovada, "REPROVADA")]
    [InlineData(DecisaoCredito.Aprovada, "APROVADA")]
    [InlineData(DecisaoCredito.Reprovada, "REPROVADA")]
    [InlineData(FaixaRisco.Baixo, "BAIXO")]
    [InlineData(FaixaRisco.Medio, "MEDIO")]
    [InlineData(FaixaRisco.Alto, "ALTO")]
    [InlineData(TipoEventoAuditoria.DecisaoRegistrada, "DECISAO_REGISTRADA")]
    public void Deve_usar_os_mesmos_textos_do_json_Quando_enum_vira_texto(object enumTexto, string textoEsperado)
    {
        string textoJson;
        if (enumTexto is StatusProposta status)
        {
            TextosEnum.Status(status).ShouldBe(textoEsperado);
            textoJson = JsonSerializer.Serialize(status, MotorCreditoJsonContext.Default.StatusProposta);
        }
        else if (enumTexto is DecisaoCredito decisao)
        {
            TextosEnum.Decisao(decisao).ShouldBe(textoEsperado);
            textoJson = JsonSerializer.Serialize(decisao, MotorCreditoJsonContext.Default.DecisaoCredito);
        }
        else if (enumTexto is FaixaRisco faixa)
        {
            TextosEnum.Faixa(faixa).ShouldBe(textoEsperado);
            textoJson = JsonSerializer.Serialize(faixa, MotorCreditoJsonContext.Default.FaixaRisco);
        }
        else
        {
            var evento = (TipoEventoAuditoria)enumTexto;
            TextosEnum.Evento(evento).ShouldBe(textoEsperado);
            textoJson = JsonSerializer.Serialize(evento, MotorCreditoJsonContext.Default.TipoEventoAuditoria);
        }

        textoJson.ShouldBe($"\"{textoEsperado}\"");
    }

    // Spec 04 - cobre RN-02, EC-16
    [Theory]
    [InlineData("aprovada")]
    [InlineData("Aprovada")]
    [InlineData("X")]
    [InlineData("")]
    public void Deve_lancar_PropostaInconsistente_Quando_texto_de_enum_e_desconhecido(string texto)
    {
        const string idProposta = "PROP-ENUM-1";
        var documentoProposta = new PropostaDocumento
        {
            IdProposta = idProposta,
            DocumentoCpf = "12345678901",
            ValorSolicitado = 25000m,
            RendaMensal = 8000m,
            Status = texto
        };
        var documentoAuditoria = new RegistroAuditoriaDocumento
        {
            IdProposta = idProposta,
            Evento = texto,
            Decisao = "APROVADA",
            PontuacaoScore = 750,
            FaixaRisco = "BAIXO",
            LimiteAprovado = 25000m,
            AvaliadoEm = DateTime.SpecifyKind(DateTime.MinValue, DateTimeKind.Utc),
            RegistradoEm = DateTime.SpecifyKind(DateTime.MinValue, DateTimeKind.Utc)
        };

        var excecaoProposta = Should.Throw<PropostaInconsistenteException>(
            () => MapeadorProposta.ParaEntidade(documentoProposta));
        var excecaoAuditoria = Should.Throw<PropostaInconsistenteException>(
            () => MapeadorAuditoria.ParaEntidade(documentoAuditoria));

        excecaoProposta.IdProposta.ShouldBe(idProposta);
        excecaoAuditoria.IdProposta.ShouldBe(idProposta);
    }
}
