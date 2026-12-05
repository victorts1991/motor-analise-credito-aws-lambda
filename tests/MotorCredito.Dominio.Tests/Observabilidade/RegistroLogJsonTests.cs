using System.Text.Json;
using MotorCredito.Dominio.Observabilidade;
using Shouldly;

namespace MotorCredito.Dominio.Tests.Observabilidade;

public sealed class RegistroLogJsonTests
{
    private static readonly DateTimeOffset DataEsperada =
        new DateTimeOffset(2026, 12, 5, 13, 0, 1, TimeSpan.Zero).AddMilliseconds(200);

    // Spec 05 - cobre RN-03, RN-05, RN-10, CA-04
    [Fact]
    public void Deve_escrever_uma_linha_json_com_campos_fixos_na_ordem_Quando_informacao_e_registrada()
    {
        var linhas = new List<string>();
        var tempo = CriarTempo();
        var registro = new RegistroLogJson(
            "processador-proposta",
            "req-123",
            linhas.Add,
            tempo);

        registro.Informacao(EventosLog.RegistroRecebido, "registro recebido");

        linhas.Single().ShouldBe(
            "{\"dataHora\":\"2026-12-05T13:00:01.200Z\",\"nivel\":\"INFO\",\"servico\":\"processador-proposta\",\"evento\":\"registro.recebido\",\"mensagem\":\"registro recebido\",\"idRequisicao\":\"req-123\"}");
    }

    // Spec 05 - cobre RN-06
    [Theory]
    [InlineData(NivelLog.Informacao, "INFO")]
    [InlineData(NivelLog.Aviso, "WARN")]
    [InlineData(NivelLog.Erro, "ERROR")]
    public void Deve_escrever_nivel_do_contrato_Quando_nivel_e_usado(NivelLog nivel, string esperado)
    {
        var linhas = new List<string>();
        var registro = new RegistroLogJson("processador-proposta", "req-123", linhas.Add, CriarTempo());

        if (nivel == NivelLog.Informacao)
        {
            registro.Informacao("teste.evento", "mensagem");
        }
        else if (nivel == NivelLog.Aviso)
        {
            registro.Aviso("teste.evento", "mensagem");
        }
        else
        {
            registro.Erro("teste.evento", "mensagem");
        }

        using var documento = JsonDocument.Parse(linhas.Single());
        documento.RootElement.GetProperty("nivel").GetString().ShouldBe(esperado);
    }

    // Spec 05 - cobre RN-03, EC-08
    [Fact]
    public void Deve_omitir_campos_nulos_Quando_campos_sao_parciais_ou_ausentes()
    {
        var linhas = new List<string>();
        var registro = new RegistroLogJson("processador-proposta", "req-123", linhas.Add, CriarTempo());

        registro.Informacao("teste.evento", "mensagem", new CamposLog());
        registro.Informacao("teste.evento", "mensagem", null);

        linhas.Count.ShouldBe(2);
        foreach (var linha in linhas)
        {
            using var documento = JsonDocument.Parse(linha);
            documento.RootElement.EnumerateObject()
                .Select(propriedade => propriedade.Name)
                .ShouldBe(new[] { "dataHora", "nivel", "servico", "evento", "mensagem", "idRequisicao" });
        }
    }

    // Spec 05 - cobre RN-04, CA-04
    [Fact]
    public void Deve_escrever_campos_na_ordem_da_tabela_Quando_todos_estao_preenchidos()
    {
        var linhas = new List<string>();
        var registro = new RegistroLogJson("processador-proposta", "req-123", linhas.Add, CriarTempo());

        registro.Informacao("teste.evento", "mensagem", new CamposLog
        {
            IdProposta = "PROP-1",
            Topico = "credito.propostas.recebidas",
            Particao = 2,
            Offset = 12,
            Quantidade = 3,
            Acao = "AvaliarEPublicar",
            Decisao = "APROVADA",
            Status = "APROVADA",
            DuracaoMs = 45,
            Motivo = "ok"
        });

        linhas.Single().ShouldBe(
            "{\"dataHora\":\"2026-12-05T13:00:01.200Z\",\"nivel\":\"INFO\",\"servico\":\"processador-proposta\",\"evento\":\"teste.evento\",\"mensagem\":\"mensagem\",\"idRequisicao\":\"req-123\",\"idProposta\":\"PROP-1\",\"topico\":\"credito.propostas.recebidas\",\"particao\":2,\"offset\":12,\"quantidade\":3,\"acao\":\"AvaliarEPublicar\",\"decisao\":\"APROVADA\",\"status\":\"APROVADA\",\"duracaoMs\":45,\"motivo\":\"ok\"}");
    }

    // Spec 05 - cobre RN-09, CA-04
    [Fact]
    public void Deve_mascarar_cpf_Quando_mensagem_ou_motivo_contem_cpf()
    {
        var linhas = new List<string>();
        var registro = new RegistroLogJson("processador-proposta", "req-123", linhas.Add, CriarTempo());

        registro.Aviso("teste.evento", "CPF 12345678901", new CamposLog
        {
            Motivo = "documento 123.456.789-01"
        });

        var texto = linhas.Single();
        texto.ShouldContain("***.***.***-**");
        texto.ShouldNotContain("12345678901");
        texto.ShouldNotContain("123.456.789-01");
    }

    // Spec 05 - cobre RN-09, EC-10
    [Fact]
    public void Deve_manter_identificadores_como_estao_Quando_idProposta_tem_onze_digitos()
    {
        var linhas = new List<string>();
        var registro = new RegistroLogJson("processador-proposta", "req-123", linhas.Add, CriarTempo());

        registro.Informacao("teste.evento", "mensagem", new CamposLog { IdProposta = "12345678901" });

        linhas.Single().ShouldContain("\"idProposta\":\"12345678901\"");
    }

    // Spec 05 - cobre RN-08, CA-04, EC-07
    [Fact]
    public void Deve_registrar_tipo_mensagem_e_pilha_sem_cpf_Quando_erro_tem_excecao_interna_com_cpf()
    {
        var linhas = new List<string>();
        var registro = new RegistroLogJson("processador-proposta", "req-123", linhas.Add, CriarTempo());
        var interna = new InvalidOperationException("CPF 12345678901");
        var excecao = new Exception("falha ao processar 123.456.789-01", interna);

        registro.Erro("teste.erro", "erro 12345678901", excecao);

        var texto = linhas.Single();
        texto.ShouldContain("\"erroTipo\":\"System.Exception\"");
        texto.ShouldContain("\"erroMensagem\":\"falha ao processar ***.***.***-**\"");
        texto.ShouldContain("***.***.***-**");
        texto.ShouldNotContain("12345678901");
        texto.ShouldNotContain("123.456.789-01");
    }

    // Spec 05 - cobre RN-03, EC-06
    [Fact]
    public void Deve_manter_uma_unica_linha_Quando_mensagem_tem_aspas_e_quebra_de_linha()
    {
        var linhas = new List<string>();
        var registro = new RegistroLogJson("processador-proposta", "req-123", linhas.Add, CriarTempo());

        registro.Informacao("teste.evento", "texto \"aspas\"\\barra\nnova linha");

        linhas.ShouldHaveSingleItem();
        linhas.Single().ShouldNotContain('\n');
        using var documento = JsonDocument.Parse(linhas.Single());
        documento.RootElement.GetProperty("mensagem").GetString().ShouldBe("texto \"aspas\"\\barra\nnova linha");
    }

    // Spec 05 - cobre RN-03
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Deve_lancar_ArgumentNull_Quando_evento_ou_mensagem_e_nulo(bool eventoNulo)
    {
        var linhas = new List<string>();
        var registro = new RegistroLogJson("processador-proposta", "req-123", linhas.Add, CriarTempo());

        if (eventoNulo)
        {
            Should.Throw<ArgumentNullException>(() => registro.Informacao(null!, "mensagem"));
        }
        else
        {
            Should.Throw<ArgumentNullException>(() => registro.Informacao("teste.evento", null!));
        }
    }

    private static TimeProvider CriarTempo()
    {
        return new TempoTeste(DataEsperada);
    }

    private sealed class TempoTeste : TimeProvider
    {
        private readonly DateTimeOffset _agora;

        public TempoTeste(DateTimeOffset agora)
        {
            _agora = agora;
        }

        public override DateTimeOffset GetUtcNow()
        {
            return _agora;
        }
    }
}
