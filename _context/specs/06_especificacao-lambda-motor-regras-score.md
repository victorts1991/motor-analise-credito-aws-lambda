# Spec 06 — Lambda motor-regras-score

- **Status:** Implementada
- **Objetivo:** implementar a regra de score de crédito como função pura no domínio e expor essa regra na Lambda `motor-regras-score`, invocada de forma síncrona pelo processador (ADR 0001). A Lambda recebe um `AvaliacaoScoreRequest`, valida a entrada e devolve um `AvaliacaoScoreResponse` com decisão, score, faixa de risco e limite. Não faz I/O, não lê relógio e não guarda estado.
- **Depende de:** [Spec 00](./00_especificacao-constituicao-e-convencoes.md), [Spec 01](./01_especificacao-estrutura-da-solution-e-empacotamento-dotnet.md), [Spec 02](./02_especificacao-contratos-de-eventos-e-modelo-de-dados.md), [Spec 03](./03_especificacao-ambiente-docker-e-localstack.md), [Spec 04](./04_especificacao-idempotencia-resiliencia-e-tratamento-de-falhas.md), [Spec 05](./05_especificacao-observabilidade-e-protecao-de-dados.md), [ADR 0001](../../docs/adr/0001-invocacao-sincrona-entre-lambdas.md)

---

## 1. Regras de Negócio (RN)

- **RN-01 — Regra simplificada, de estudo.** A regra abaixo é deliberadamente simples e explicável, feita para estudo. Ela não representa uma política de crédito real: não há juros, histórico, bureau nem prazo escolhido pelo cliente.
- **RN-02 — Comprometimento de renda.** O motor estima uma parcela dividindo o valor solicitado por um **prazo de referência fixo de 24 meses**, sem juros. O comprometimento é a razão entre essa parcela e a renda mensal: `comprometimento = (valorSolicitado / 24) / rendaMensal`.
- **RN-03 — Score por faixa de comprometimento.** O score é escolhido pela primeira linha verdadeira da tabela abaixo. As duas colunas da esquerda são equivalentes: a terceira mostra como o código faz a comparação (seção 4.2).

  | Comprometimento | Equivale a | Comparação no código | `pontuacaoScore` |
  | --- | --- | --- | --- |
  | até 10% | valor ≤ 2,4 × renda | `valor / 2,4 <= renda` | 900 |
  | até 20% | valor ≤ 4,8 × renda | `valor / 4,8 <= renda` | 750 |
  | até 30% | valor ≤ 7,2 × renda | `valor / 7,2 <= renda` | 600 |
  | até 40% | valor ≤ 9,6 × renda | `valor / 9,6 <= renda` | 450 |
  | até 50% | valor ≤ 12 × renda | `valor / 12 <= renda` | 300 |
  | acima de 50% | — | — | 150 |

  Os limites de cada linha são **inclusivos**: um comprometimento de exatamente 10% recebe 900.
- **RN-04 — Faixa de risco pelo score.**

  | Score | `faixaRisco` |
  | --- | --- |
  | 700 ou mais | `BAIXO` |
  | de 500 a 699 | `MEDIO` |
  | abaixo de 500 | `ALTO` |

- **RN-05 — Decisão pela faixa.** `BAIXO` e `MEDIO` → `APROVADA`. `ALTO` → `REPROVADA`.
- **RN-06 — Limite aprovado.**
  - **Se a decisão for `APROVADA`:** `limiteAprovado = mínimo(valorSolicitado, capacidade)`, sendo `capacidade = rendaMensal × 4,8`. A capacidade é o valor que mantém a parcela em 20% da renda, no prazo de 24 meses. Ela é **truncada** para duas casas decimais (nunca arredondada para cima), para o limite nunca passar da capacidade.
  - **Consequências:**
    - em `BAIXO`, o limite é sempre o valor pedido;
    - em `MEDIO`, é uma aprovação parcial, com limite menor que o pedido e sempre maior que zero.
  - **Se a decisão for `REPROVADA`:** `limiteAprovado = 0`.
- **RN-07 — Saída sempre válida pelo contrato.** Toda resposta do motor respeita a RN-08 da spec 02:
  - score entre 0 e 1000;
  - limite com até duas casas decimais;
  - limite maior que zero quando `APROVADA` e igual a zero quando `REPROVADA`;
  - o `idProposta` da resposta é o mesmo da entrada.
- **RN-08 — Função pura e determinística.** `MotorScore.Avaliar` fica no domínio. Ele não lê relógio, ambiente, rede nem banco, e a mesma entrada sempre produz a mesma saída. Nenhum valor extremo aceito pela spec 02 gera estouro numérico: as comparações dividem o valor em vez de multiplicar a renda (seção 4.2).
- **RN-09 — Validação da entrada.** O motor aceita a entrada só se:
  - o `idProposta` seguir a regra da RN-07 da spec 02;
  - `valorSolicitado` e `rendaMensal` forem maiores que zero e tiverem até duas casas decimais (spec 02, RN-05).

  A leitura do JSON usa o `LeitorDeContratos` (spec 02, RN-09), que ganha um método para o `AvaliacaoScoreRequest`. Os erros seguem a ordem dos campos do contrato e nunca contêm valores.
- **RN-10 — Entrada inválida vira `FunctionError`.** Se a entrada for inválida, a Lambda registra o evento `score.recusado` e lança `EntradaScoreInvalidaException`. A AWS (e o LocalStack) devolve então a resposta com `FunctionError` preenchido, que o processador trata como falha (ADR 0001, item 3; spec 07). A mensagem da exceção lista só os campos e os motivos, nunca os valores.
- **RN-11 — Handler com `Stream`.** O handler recebe e devolve `Stream`. A entrada é lida pelo `LeitorDeContratos`, e a saída é escrita com `MotorCreditoJsonContext.Default.AvaliacaoScoreResponse`. Assim, as opções estritas do contexto da spec 02 valem nos dois sentidos, sem depender da configuração do serializador da Lambda. Isso substitui, para o motor, a troca de serializador prevista na spec 01.
- **RN-12 — Log estruturado.** A Lambda usa o `RegistroLogJson` da spec 05:
  - em sucesso, um evento `score.calculado`, com `idProposta`, `decisao` e `duracaoMs`;
  - em entrada inválida, um evento `score.recusado`, de nível `ERROR`, com `motivo` (os campos inválidos). Sem `idProposta`: a leitura que falhou não devolve o objeto;
  - valores monetários não vão para o log.

---

## 2. Comportamento Esperado

1. O processador (spec 07) invoca o `motor-regras-score` com `RequestResponse` e o corpo:
   ```json
   {"idProposta":"PROP-2026-001","valorSolicitado":25000,"rendaMensal":8000}
   ```
2. A Lambda lê o corpo com o `LeitorDeContratos`. Se a leitura falhar, vale a RN-10.
3. O `MotorScore.Avaliar` calcula o resultado. Neste exemplo, o comprometimento é `(25000 / 24) / 8000 ≈ 13%`, então o score é 750, a faixa é `BAIXO`, a decisão é `APROVADA`, e o limite é o mínimo entre 25000 e `8000 × 4,8 = 38400`, ou seja, 25000.
4. A Lambda registra `score.calculado` e devolve:
   ```json
   {"idProposta":"PROP-2026-001","decisao":"APROVADA","pontuacaoScore":750,"faixaRisco":"BAIXO","limiteAprovado":25000}
   ```

Exemplos para conferir a regra, todos com renda de 10000:

| Valor solicitado | Comprometimento | Score | Faixa | Decisão | Limite |
| --- | --- | --- | --- | --- | --- |
| 24000 | 10% | 900 | BAIXO | APROVADA | 24000 |
| 48000 | 20% | 750 | BAIXO | APROVADA | 48000 |
| 60000 | 25% | 600 | MEDIO | APROVADA | 48000 (parcial) |
| 90000 | 37,5% | 450 | ALTO | REPROVADA | 0 |
| 150000 | 62,5% | 150 | ALTO | REPROVADA | 0 |

---

## 3. Arquivos e Onde Alterar

| Arquivo | Ação | O que muda |
| --- | --- | --- |
| `src/MotorCredito.Dominio/Score/RegrasScore.cs` | criar | Constantes da regra (seção 4.1) |
| `src/MotorCredito.Dominio/Score/MotorScore.cs` | criar | RN-02 a RN-08 |
| `src/MotorCredito.Dominio/Contratos/ValidadorAvaliacaoScoreRequest.cs` | criar | RN-09 |
| `src/MotorCredito.Dominio/Contratos/LeitorDeContratos.cs` | alterar | Novo método `LerAvaliacaoScoreRequest` (RN-09) |
| `src/MotorCredito.Dominio/Erros/EntradaScoreInvalidaException.cs` | criar | RN-10 |
| `src/MotorCredito.Dominio/Observabilidade/EventosLog.cs` | alterar | `ScoreCalculado` e `ScoreRecusado` (RN-12) |
| `src/MotorCredito.Lambda.MotorRegrasScore/Function.cs` | alterar | Handler real (seção 4.5) |
| `tests/MotorCredito.Dominio.Tests/Score/MotorScoreTests.cs` | criar | Seção 5.1 |
| `tests/MotorCredito.Dominio.Tests/Contratos/ValidadorAvaliacaoScoreRequestTests.cs` | criar | Seção 5.1 |
| `tests/MotorCredito.Dominio.Tests/Contratos/LeitorDeContratosTests.cs` | alterar | Testes do novo método |
| `tests/MotorCredito.Dominio.Tests/Observabilidade/EventosLogTests.cs` | alterar | Lista de eventos com os dois novos |
| `tests/MotorCredito.Lambda.MotorRegrasScore.Tests/FunctionTests.cs` | alterar | Troca o teste do esqueleto pelos da seção 5.2 |

**Não mudam:**
- o processador, o despachante, a consulta e o *poller*;
- a infraestrutura, o `docker-compose.yml`, o `.env.example` e os scripts;
- a solution (15 projetos) e os pacotes: esta spec não cria projeto nem pacote;
- o `.csproj` do motor, que continua referenciando só o domínio (spec 00);
- o README: nenhum comando muda.

---

## 4. Implementação Detalhada

### 4.1 `RegrasScore`

Namespace `MotorCredito.Dominio.Score`. Classe `public static`, com as constantes que tornam a regra legível e testável:

| Constante | Tipo | Valor |
| --- | --- | --- |
| `PrazoReferenciaMeses` | `int` | `24` |
| `MultiplicadorCapacidade` | `decimal` | `4.8m` (20% × 24) |
| `ScoreMinimoBaixo` | `int` | `700` |
| `ScoreMinimoMedio` | `int` | `500` |

A tabela da RN-03 fica num campo `private static readonly`, como uma lista de pares (`multiplicador`, `score`), na ordem da tabela: `(2.4m, 900)`, `(4.8m, 750)`, `(7.2m, 600)`, `(9.6m, 450)`, `(12m, 300)`. O score padrão, quando nenhuma linha vale, é `150`.

### 4.2 `MotorScore.Avaliar`

Namespace `MotorCredito.Dominio.Score`. Classe `public static`, com `AvaliacaoScoreResponse Avaliar(AvaliacaoScoreRequest request)`:

1. Se `request` for `null`: `ArgumentNullException`.
2. Valida com `ValidadorAvaliacaoScoreRequest.Validar(request)`. Se houver erros, lança `EntradaScoreInvalidaException(erros)`.
3. **Score:** percorre a tabela e usa a primeira linha em que `request.ValorSolicitado / multiplicador <= request.RendaMensal`. Se nenhuma linha valer, o score é `150`.
   - **Por que dividir, e não multiplicar:** `rendaMensal × 12` pode estourar o `decimal` quando a renda é muito grande. Dividir o valor nunca estoura.
   - **Por que a divisão não erra nos limites:** quando o valor é exatamente `multiplicador × renda`, a divisão dá a renda exata. Em valores realistas (até bilhões), o `decimal` tem dígitos de sobra para os outros casos. Perto de `decimal.MaxValue`, a regra garante só que não há estouro (EC-04), não a precisão no limite de uma faixa.
4. **Faixa:** score ≥ `ScoreMinimoBaixo` → `Baixo`; score ≥ `ScoreMinimoMedio` → `Medio`; senão, `Alto`.
5. **Decisão:** `Alto` → `Reprovada`; senão, `Aprovada`.
6. **Limite:** se `Reprovada`, `0m`. Se `Aprovada`, compara `request.ValorSolicitado / MultiplicadorCapacidade <= request.RendaMensal`:
   - se for verdade, o limite é o valor solicitado;
   - se não for, o limite é `decimal.Round(request.RendaMensal * MultiplicadorCapacidade, 2, MidpointRounding.ToZero)`. Esse ramo só acontece em `MEDIO`, em que a renda é menor que `valor / 4,8`, então a multiplicação não estoura.
   - O `decimal` guarda a escala: `10000 × 4.8` dá `48000.0`, e o JSON escreve `48000.0`. É o mesmo valor que `48000`, válido pelo contrato; os testes comparam valores, não texto.
7. Devolve `new AvaliacaoScoreResponse(request.IdProposta, decisao, score, faixa, limite)`.

### 4.3 Validação e leitura da entrada

- **`ValidadorAvaliacaoScoreRequest`** (`MotorCredito.Dominio.Contratos`): classe `public static` com `IReadOnlyList<ErroValidacao> Validar(AvaliacaoScoreRequest request)`, no mesmo padrão do `ValidadorPropostaRecebida`, usando o `RegrasDeCampo`:
  - `idProposta`: `"formato inválido"`;
  - `valorSolicitado`: `"deve ser maior que zero"` ou `"deve ter no máximo duas casas decimais"`;
  - `rendaMensal`: as mesmas mensagens.

  Os erros seguem a ordem dos campos do contrato, e todos são devolvidos.
- **`LeitorDeContratos.LerAvaliacaoScoreRequest(ReadOnlySpan<byte> utf8Json)`:** segue o mesmo padrão dos outros dois métodos: `JsonException` vira erro `"payload inválido"`, o literal `null` vira `"payload vazio ou null"`, e o resto passa pelo validador acima.

### 4.4 `EntradaScoreInvalidaException`

Namespace `MotorCredito.Dominio.Erros`. Classe `sealed`, herda de `MotorCreditoException`.
- Construtor: `(IReadOnlyList<ErroValidacao> erros)`.
- Propriedade: `Erros`.
- Mensagem: `"Entrada do motor de score inválida: <campo> (<motivo>); <campo> (<motivo>)"`, sem nenhum valor.

### 4.5 `Function` do `motor-regras-score`

- **Construtores** (spec 00, seção 4.4; mesmo padrão da spec 05):
  - `Function()`: `this(ServicoLog.Ler(Environment.GetEnvironmentVariable), TimeProvider.System)`;
  - `Function(string servico, TimeProvider tempo)`.

  O `TimeProvider` é usado **só** para a `duracaoMs` do log e para o `dataHora` do `RegistroLogJson`, nunca na regra (RN-08).
- **Assinatura:** `public Stream FunctionHandler(Stream entrada, ILambdaContext contexto)`. O atributo `[assembly: LambdaSerializer(...)]` continua como está; com `Stream` ele não é usado.
- **Passos do handler:**
  1. guarda `tempo.GetTimestamp()` e cria o `RegistroLogJson`, como na spec 05;
  2. copia a `entrada` para um `MemoryStream` e chama `LeitorDeContratos.LerAvaliacaoScoreRequest`;
  3. **se a leitura falhar:**
     - registra `Erro(EventosLog.ScoreRecusado, "entrada do motor de score inválida", campos: new CamposLog { Motivo = <"campo: motivo; ..."> })`;
     - lança `EntradaScoreInvalidaException(erros)`;
  4. **se a leitura der certo:**
     - chama `MotorScore.Avaliar`;
     - registra `Informacao(EventosLog.ScoreCalculado, "score calculado", new CamposLog { IdProposta, Decisao, DuracaoMs })`, com `Decisao` igual a `"APROVADA"` ou `"REPROVADA"` (um `switch` no próprio `Function`);
     - serializa a resposta com `MotorCreditoJsonContext.Default.AvaliacaoScoreResponse` num `MemoryStream` novo, volta a posição para `0` e devolve esse stream.

### 4.6 `EventosLog`

Entram duas constantes:
- `ScoreCalculado = "score.calculado"`;
- `ScoreRecusado = "score.recusado"`.

O teste `Deve_seguir_o_formato_do_catalogo_Quando_constante_de_EventosLog_e_lida` (spec 05) passa a esperar as quatro constantes.

---

## 5. Testes

### 5.1 Unitários — `MotorCredito.Dominio.Tests`

| Teste | Classe | Cobre |
| --- | --- | --- |
| `Deve_calcular_score_faixa_decisao_e_limite_Quando_entrada_e_valida` (`[Theory]` com `TheoryData`, um caso por linha da tabela 5.1.1; `decimal` não cabe em `InlineData`) | `MotorScoreTests` | RN-02 a RN-06, CA-02, EC-01 |
| `Deve_truncar_capacidade_Quando_aprovacao_e_parcial` (renda `1234.57`, valor `6000` → limite `5925.93`, e não `5925.94`) | `MotorScoreTests` | RN-06, EC-02 |
| `Deve_ter_limite_positivo_Quando_aprovacao_parcial_tem_renda_minima` (renda `0.01`, valor `0.06` → `MEDIO`, limite `0.04`) | `MotorScoreTests` | RN-06, EC-03 |
| `Deve_avaliar_sem_estouro_Quando_valores_sao_extremos` (`[Theory]`: valor `0.01` e renda `decimal.MaxValue`; valor `decimal.MaxValue` e renda `0.01`) | `MotorScoreTests` | RN-08, EC-04 |
| `Deve_produzir_resposta_valida_pelo_contrato_Quando_entrada_e_valida` (`[Theory]` com pelo menos 10 combinações; cada resposta, convertida em `PropostaAvaliadaEvent` com uma data fixa, não tem erros no `ValidadorPropostaAvaliada`, e o `idProposta` é o da entrada) | `MotorScoreTests` | RN-07, CA-03 |
| `Deve_devolver_mesmo_resultado_Quando_mesma_entrada_e_avaliada_duas_vezes` | `MotorScoreTests` | RN-08 |
| `Deve_lancar_EntradaScoreInvalida_sem_valores_Quando_entrada_viola_regras` (`[Theory]`: id com espaço, valor `0`, valor negativo, renda `0`, valor com 3 casas, renda com 3 casas; a mensagem não contém o valor enviado) | `MotorScoreTests` | RN-09, RN-10, EC-05 |
| `Deve_lancar_EntradaScoreInvalida_Quando_idProposta_e_vazio` (id vazio fica fora do teste anterior, porque todo texto contém `""`) | `MotorScoreTests` | RN-09, RN-10, EC-05 |
| `Deve_lancar_ArgumentNull_Quando_request_e_nulo` | `MotorScoreTests` | RN-08 |
| `Deve_herdar_de_MotorCreditoException_Quando_entrada_e_invalida` | `MotorScoreTests` | RN-10 |
| `Deve_nao_ter_erros_Quando_request_e_valido` | `ValidadorAvaliacaoScoreRequestTests` | RN-09 |
| `Deve_devolver_erro_do_campo_Quando_campo_viola_regra` (`[Theory]`, uma regra por caso) | `ValidadorAvaliacaoScoreRequestTests` | RN-09 |
| `Deve_devolver_todos_os_erros_na_ordem_dos_campos_Quando_ha_varios_erros` | `ValidadorAvaliacaoScoreRequestTests` | RN-09 |
| `Deve_ler_request_Quando_json_de_avaliacao_e_valido` | `LeitorDeContratosTests` | RN-09 |
| `Deve_devolver_falha_sem_excecao_Quando_json_de_avaliacao_e_invalido` (`[Theory]`: JSON quebrado, literal `null`, campo ausente, número como texto, campo com outra caixa) | `LeitorDeContratosTests` | RN-09, EC-06 |
| `Deve_ignorar_campo_desconhecido_Quando_json_de_avaliacao_tem_campo_a_mais` | `LeitorDeContratosTests` | RN-09 |

O teste `Deve_seguir_o_formato_do_catalogo_Quando_constante_de_EventosLog_e_lida` é **alterado** para esperar as quatro constantes (RN-12).

#### 5.1.1 Tabela de casos (renda 10000, exceto quando indicado)

Cada limite de faixa aparece exato e com 0,01 a mais (EC-01).

| Valor | Score | Faixa | Decisão | Limite |
| --- | --- | --- | --- | --- |
| 24000 | 900 | BAIXO | APROVADA | 24000 |
| 24000.01 | 750 | BAIXO | APROVADA | 24000.01 |
| 48000 | 750 | BAIXO | APROVADA | 48000 |
| 48000.01 | 600 | MEDIO | APROVADA | 48000 |
| 72000 | 600 | MEDIO | APROVADA | 48000 |
| 72000.01 | 450 | ALTO | REPROVADA | 0 |
| 96000 | 450 | ALTO | REPROVADA | 0 |
| 96000.01 | 300 | ALTO | REPROVADA | 0 |
| 120000 | 300 | ALTO | REPROVADA | 0 |
| 120000.01 | 150 | ALTO | REPROVADA | 0 |
| 25000 (renda 8000) | 750 | BAIXO | APROVADA | 25000 |

### 5.2 Unitários — `MotorCredito.Lambda.MotorRegrasScore.Tests`

O teste do esqueleto da spec 01 é **substituído**. Todos os testes usam `new Function("motor-regras-score", tempoFalso)`, um `ILambdaContext` falso com `AwsRequestId` e as linhas capturadas do `ILambdaLogger.LogLine`, como na spec 05.

| Teste | Cobre |
| --- | --- |
| `Deve_devolver_json_do_contrato_Quando_entrada_e_valida` (entrada do exemplo da seção 2; a saída, lida com o `MotorCreditoJsonContext`, tem 750, `BAIXO`, `APROVADA` e 25000, e o texto JSON tem `"decisao":"APROVADA"`) | RN-11, CA-04 |
| `Deve_registrar_score_calculado_com_idProposta_e_decisao_Quando_avaliacao_termina` (uma linha `score.calculado`, com `idProposta`, `decisao`, `duracaoMs` e `servico`; sem `valorSolicitado` nem `rendaMensal`) | RN-12, CA-05 |
| `Deve_lancar_e_registrar_score_recusado_Quando_entrada_e_invalida` (`[Theory]`: JSON quebrado, campo ausente, valor `0`; lança `EntradaScoreInvalidaException`, e a linha `score.recusado` tem nível `ERROR` e `motivo` com o nome do campo) | RN-10, RN-12, CA-05 |
| `Deve_nao_registrar_valores_Quando_entrada_e_invalida` (entrada com valor `123.456`; nenhuma linha de log nem a mensagem da exceção contêm `123.456`) | RN-10, RN-12 |

### 5.3 Arquitetura

Os testes existentes continuam passando sem alteração e cobrem a RN-08:
- o motor referencia só o domínio;
- o domínio não tem pacotes;
- a solution tem 15 projetos;
- o handler continua `MotorCredito.Lambda.MotorRegrasScore::MotorCredito.Lambda.MotorRegrasScore.Function::FunctionHandler`.

### 5.4 Verificações manuais

Rodar na ordem, na raiz do repositório, com o `.env` preenchido e o Docker aberto.

| ID | Comando | Resultado esperado | Cobre |
| --- | --- | --- | --- |
| VM-01 | `dotnet test 2>&1 \| grep -E 'Aprovado!\|Com falha!'` | 8 linhas com `Com falha: 0` | CA-01 |
| VM-02 | `./scripts/empacotar-lambdas.sh > /dev/null && docker compose up -d --build --wait; echo $?` | `0` | CA-06 |
| VM-03 | `./scripts/aws-local.sh lambda invoke --function-name motor-regras-score --cli-binary-format raw-in-base64-out --payload '{"idProposta":"PROP-VM06-1","valorSolicitado":25000,"rendaMensal":8000}' /tmp/motor.json; cat /tmp/motor.json; echo` | `StatusCode: 200`, sem `FunctionError`, e o arquivo com `{"idProposta":"PROP-VM06-1","decisao":"APROVADA","pontuacaoScore":750,"faixaRisco":"BAIXO","limiteAprovado":25000}` | RN-11, CA-06 |
| VM-04 | O mesmo da VM-03 com `{"idProposta":"PROP-VM06-2","valorSolicitado":60000,"rendaMensal":10000}` e depois com `{"idProposta":"PROP-VM06-3","valorSolicitado":90000,"rendaMensal":10000}` | Primeiro: `APROVADA`, 600, `MEDIO`, limite `48000.0` (seção 4.2). Segundo: `REPROVADA`, 450, `ALTO`, limite 0. | RN-03 a RN-06, CA-06 |
| VM-05 | O mesmo da VM-03 com `{"idProposta":"PROP-VM06-4","valorSolicitado":0,"rendaMensal":8000}` | `"FunctionError": "Unhandled"`. O arquivo traz `EntradaScoreInvalidaException` e a mensagem cita `valorSolicitado` sem o valor `0` ao lado. | RN-10, CA-06 |
| VM-06 | `./scripts/aws-local.sh logs tail /aws/lambda/motor-regras-score --since 10m --format short \| grep -o '{"dataHora.*}' \| python3 -c 'import sys,json; [print(d["nivel"], d["servico"], d["evento"], d.get("idProposta"), d.get("decisao"), "valorSolicitado" in d) for d in map(json.loads, sys.stdin)]'` | Três linhas `INFO motor-regras-score score.calculado PROP-VM06-<n> <decisão> False` e uma `ERROR motor-regras-score score.recusado None None False`. O Python não acusa erro de JSON. | RN-12, CA-05 |
| VM-07 | `docker compose down` | Ambiente desligado | — |

---

## 6. Critérios de Aceitação (CA)

- **CA-01** — `dotnet build` termina sem erros e sem warnings, `dotnet test` passa, e a solution continua com 15 projetos.
- **CA-02** — `MotorScore.Avaliar` devolve exatamente os valores da tabela 5.1.1, inclusive nos limites das faixas, sem estouro em valores extremos.
- **CA-03** — Toda resposta do motor é válida pela RN-08 da spec 02.
- **CA-04** — A Lambda devolve o JSON do contrato `AvaliacaoScoreResponse`, escrito com o `MotorCreditoJsonContext`.
- **CA-05** — A Lambda registra `score.calculado` ou `score.recusado` em JSON, sem valores monetários.
- **CA-06** — No LocalStack, a invocação direta devolve as decisões esperadas, e uma entrada inválida devolve `FunctionError`.

---

## 7. Non-Goals

- **Política de crédito real:** juros, prazo escolhido, histórico, bureau, renda comprometida com outras dívidas e idade.
- **Chamada pelo processador:** o `IMotorScoreClient`, o tratamento de `FunctionError` no chamador e a gravação da decisão são da spec 07.
- **Configuração da regra por variável de ambiente.** Os números da regra são regra de negócio, versionada no código e nesta spec, e não configuração.
- **Native AOT e troca do serializador da Lambda:** o handler com `Stream` (RN-11) dispensa a troca.
- **Validação do dígito verificador** e qualquer uso do CPF: o motor não recebe CPF (spec 02, RN-10).
- **Alterações no README.** A tabela de exemplos desta spec já documenta a regra.

---

## 8. Edge Cases

- **EC-01 — Comprometimento exatamente no limite de uma faixa** (10%, 20%, 30%, 40%, 50%). Fica na faixa de cima, a melhor: os limites são inclusivos (RN-03). Um centavo a mais já cai na faixa de baixo.
- **EC-02 — Capacidade com mais de duas casas** (`1234.57 × 4,8 = 5925.936`). É truncada para `5925.93`, nunca arredondada para cima.
- **EC-03 — Aprovação parcial com a menor renda possível** (`0.01`). O limite é `0.04`, ainda maior que zero, então a resposta continua válida pela RN-08 da spec 02.
- **EC-04 — Valores extremos aceitos pela spec 02** (próximos de `decimal.MaxValue`). Não há `OverflowException`: as comparações dividem o valor, e a multiplicação do limite só acontece quando a renda é pequena o bastante (seção 4.2).
- **EC-05 — Entrada inválida passada direto ao `MotorScore.Avaliar`.** Lança `EntradaScoreInvalidaException`, sem valores na mensagem. O processador (spec 07) só envia propostas já validadas com as mesmas regras, então isso só acontece por erro de programação ou numa invocação manual.
- **EC-06 — Corpo da invocação que não é o contrato** (JSON quebrado, `null`, campo ausente, número como texto, nome de campo com outra caixa). O `LeitorDeContratos` devolve falha sem lançar `JsonException`, e a Lambda segue a RN-10.