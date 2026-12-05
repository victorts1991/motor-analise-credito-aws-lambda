# Spec 05 — Observabilidade e Proteção de Dados

- **Status:** Implementada
- **Objetivo:** definir e implementar, no domínio, a máscara do CPF, a limpeza de CPF em texto livre e um registro de log estruturado em JSON, com um conjunto fechado de campos e com campos de correlação. As duas Lambdas acionadas por Kafka passam a usar esse log. As specs 06 a 09 usam estas peças sem redefini-las.
- **Depende de:** [Spec 00](./00_especificacao-constituicao-e-convencoes.md), [Spec 02](./02_especificacao-contratos-de-eventos-e-modelo-de-dados.md), [Spec 03](./03_especificacao-ambiente-docker-e-localstack.md), [Spec 04](./04_especificacao-idempotencia-resiliencia-e-tratamento-de-falhas.md)

---

## 1. Regras de Negócio (RN)

- **RN-01 — Máscara do CPF.** `MascaraCpf.Mascarar(string? cpf)` recebe o CPF armazenado (11 dígitos ASCII, sem pontuação, spec 02 RN-07) e devolve `***.DDD.DDD-**`, mostrando só do 4º ao 9º dígito. Exemplo: `12345678901` → `***.456.789-**`. Qualquer outra entrada (`null`, vazia, com pontuação, com outro tamanho, com letras ou com dígitos não ASCII) devolve a máscara fixa `***.***.***-**`, sem nenhum dígito da entrada. O método nunca lança exceção. É a máscara usada na resposta HTTP da consulta (spec 09) e em qualquer lugar que precise mostrar parte do CPF.
- **RN-02 — Limpeza de CPF em texto livre.** `SanitizadorTexto.Sanitizar(string? texto)` troca por `***.***.***-**` toda sequência com forma de CPF:
  - 11 dígitos seguidos, que não fazem parte de uma sequência maior de dígitos;
  - o formato com pontuação `000.000.000-00`.

  Sequências com 10 dígitos ou menos, ou com 12 ou mais, ficam intactas. `null` vira texto vazio. O resto do texto não muda. O método nunca lança exceção.
- **RN-03 — Uma linha JSON por evento de log.** Cada evento de log é um único objeto JSON, em uma única linha, escrito pelo `ILambdaLogger.LogLine` da invocação. Os campos seguem a ordem e os nomes da seção 4.4. Campos sem valor são **omitidos**, e não escritos como `null`.
- **RN-04 — Campos fechados.** Além dos campos fixos (`dataHora`, `nivel`, `servico`, `evento`, `mensagem`, `idRequisicao`), um evento de log só pode ter os campos da classe `CamposLog` (seção 4.3). Não existe dicionário livre nem forma de registrar um objeto inteiro. Chave, valor e payload de mensagem, e o CPF (mascarado ou não), **nunca** são campos de log. Incluir um campo novo em `CamposLog` exige alterar esta spec.
- **RN-05 — Correlação.** Todo evento de log tem:
  - `servico`: o nome da função, lido **uma vez**, no *cold start*, da variável `AWS_LAMBDA_FUNCTION_NAME` (definida pelo runtime da Lambda; não entra no `.env.example`);
  - `idRequisicao`: o `AwsRequestId` da invocação;
  - `idProposta`, quando a proposta é conhecida (specs 07 a 09).

  Com esses campos, dá para seguir uma proposta entre as Lambdas.
- **RN-06 — Níveis.** Os níveis são `INFO`, `WARN` e `ERROR`, escritos assim no campo `nivel` para serem reconhecidos por ferramentas de log.
- **RN-07 — Catálogo de eventos.** O campo `evento` é um código fixo, em minúsculas e separado por ponto (`lote.processado`), definido como constante na classe `EventosLog`. Esta spec cria `registro.recebido` e `lote.processado`. As specs 06 a 09 acrescentam os seus. Texto livre vai em `mensagem`, nunca em `evento`.
- **RN-08 — Erros sem dados sensíveis.** Um evento de erro pode trazer:
  - `erroTipo`: o nome completo do tipo da exceção;
  - `erroMensagem`: a mensagem da exceção, passada pelo `SanitizadorTexto`;
  - `erroPilha`: o `ToString()` da exceção, que inclui as exceções internas e a pilha, também passado pelo `SanitizadorTexto`.
- **RN-09 — Limpeza dos campos de texto livre.** `mensagem`, `motivo`, `erroMensagem` e `erroPilha` sempre passam pelo `SanitizadorTexto` antes de serem escritos. Os campos que são identificadores (`servico`, `evento`, `idRequisicao`, `idProposta`, `topico`, `acao`, `decisao`, `status`) são escritos como estão (EC-10).
- **RN-10 — Data do log.** `dataHora` vem do `TimeProvider` injetado, em UTC, no formato `yyyy-MM-ddTHH:mm:ss.fffZ` (o mesmo dos eventos, spec 02 RN-06).
- **RN-11 — Peças no domínio, sem I/O.** A máscara, o sanitizador e o registro de log ficam no `MotorCredito.Dominio`. O registro de log não escreve em lugar nenhum: ele monta a linha e a entrega a uma `Action<string>` recebida no construtor. Assim, o domínio continua sem pacotes (spec 00, RN-03), e todas as Lambdas, inclusive o motor, podem usá-lo.
- **RN-12 — Lambdas acionadas por Kafka passam a usar o log.** O `processador-proposta` e o `despachante-notificacao` trocam o `LogInformation` provisório da spec 03 pelo registro de log desta spec:
  - um evento `registro.recebido` por registro, com `topico`, `particao` e `offset`;
  - um evento `lote.processado` no fim, com `quantidade` e `duracaoMs`.

  O valor devolvido pelo handler continua o mesmo (`<nome>: lote com <n> registro(s)`). O comportamento da RN-08 da spec 03 continua valendo: nada de chave ou valor da mensagem.

---

## 2. Comportamento Esperado

Do ponto de vista de quem opera o ambiente local:

1. Publica um evento com `./scripts/publicar-evento-teste.sh`.
2. Lê o log do `processador-proposta` com `./scripts/aws-local.sh logs tail /aws/lambda/processador-proposta`, e cada linha da aplicação é um JSON como:

```json
{"dataHora":"2026-12-05T13:00:01.200Z","nivel":"INFO","servico":"processador-proposta","evento":"registro.recebido","mensagem":"registro recebido","idRequisicao":"3f1c...","topico":"credito.propostas.recebidas","particao":2,"offset":0}
{"dataHora":"2026-12-05T13:00:01.205Z","nivel":"INFO","servico":"processador-proposta","evento":"lote.processado","mensagem":"lote com 1 registro(s)","idRequisicao":"3f1c...","quantidade":1,"duracaoMs":5}
```

3. Pode filtrar por `evento`, `idRequisicao` ou, a partir da spec 07, `idProposta`, e nenhuma linha contém CPF.

Do ponto de vista de quem escreve as specs 06 a 09:

- Cria um `RegistroLogJson` por invocação e chama `Informacao`, `Aviso` ou `Erro`, com um código de `EventosLog` e um `CamposLog`.
- Usa `MascaraCpf.Mascarar` para mostrar o CPF na resposta HTTP (spec 09).

---

## 3. Arquivos e Onde Alterar

| Arquivo | Ação | O que muda |
| --- | --- | --- |
| `src/MotorCredito.Dominio/Protecao/MascaraCpf.cs` | criar | RN-01 |
| `src/MotorCredito.Dominio/Protecao/SanitizadorTexto.cs` | criar | RN-02 |
| `src/MotorCredito.Dominio/Observabilidade/NivelLog.cs` | criar | Enum da RN-06 |
| `src/MotorCredito.Dominio/Observabilidade/CamposLog.cs` | criar | RN-04 |
| `src/MotorCredito.Dominio/Observabilidade/EventosLog.cs` | criar | RN-07 |
| `src/MotorCredito.Dominio/Observabilidade/IRegistroLog.cs` | criar | Interface do registro de log |
| `src/MotorCredito.Dominio/Observabilidade/RegistroLogJson.cs` | criar | RN-03, RN-05, RN-08 a RN-11 |
| `src/MotorCredito.Dominio/Observabilidade/ServicoLog.cs` | criar | Leitura do nome do serviço (RN-05) |
| `src/MotorCredito.Lambda.ProcessadorProposta/Function.cs` | alterar | RN-12 |
| `src/MotorCredito.Lambda.DespachanteNotificacao/Function.cs` | alterar | RN-12 |
| `tests/MotorCredito.Dominio.Tests/Protecao/*.cs` | criar | Testes da máscara e do sanitizador |
| `tests/MotorCredito.Dominio.Tests/Observabilidade/*.cs` | criar | Testes do registro de log |
| `tests/MotorCredito.Lambda.ProcessadorProposta.Tests/FunctionTests.cs` | alterar | Asserções passam a ler o JSON (seção 5.2) |
| `tests/MotorCredito.Lambda.DespachanteNotificacao.Tests/FunctionTests.cs` | alterar | Idem |
| `.github/instructions/csharp-lambda.instructions.md` | alterar | Seção "Erros e logs" (seção 4.7) |
| `README.md` | alterar | Seção 5 (seção 4.8) |

**Não mudam:**
- o `motor-regras-score` e o `consulta-proposta` (passam a registrar log nas specs 06 e 09);
- o *poller* (Non-Goals);
- a infraestrutura, os repositórios, o `docker-compose.yml`, o `.env.example` e os scripts;
- a solution, que continua com 15 projetos; esta spec não cria projeto nem pacote.

---

## 4. Implementação Detalhada

### 4.1 Proteção de dados

Namespace `MotorCredito.Dominio.Protecao`. As duas classes são `static`.

- **`MascaraCpf.Mascarar(string? cpf)`**
  - Se `cpf` tiver exatamente 11 caracteres de `'0'` a `'9'`: devolve `"***." + cpf[3..6] + "." + cpf[6..9] + "-**"`.
  - Caso contrário: devolve a constante `MascaraFixa = "***.***.***-**"`, que é pública.
- **`SanitizadorTexto.Sanitizar(string? texto)`**
  - Usa uma expressão regular gerada em tempo de compilação (`[GeneratedRegex]`), que é compatível com Native AOT, com o padrão `(?<![0-9])[0-9]{3}\.?[0-9]{3}\.?[0-9]{3}-?[0-9]{2}(?![0-9])`.
  - Usa a classe `[0-9]`, e não `\d`, para não reconhecer dígitos não ASCII.
  - Troca cada ocorrência por `MascaraCpf.MascaraFixa`.

### 4.2 Nível e catálogo de eventos

Namespace `MotorCredito.Dominio.Observabilidade`.

- **`NivelLog`:** `Informacao = 1` (`INFO`), `Aviso = 2` (`WARN`) e `Erro = 3` (`ERROR`). O texto é escrito pelo próprio `RegistroLogJson`, então o enum não leva atributos de JSON.
- **`EventosLog`:** classe `static` com constantes `public const string`:
  - `RegistroRecebido = "registro.recebido"`
  - `LoteProcessado = "lote.processado"`

### 4.3 `CamposLog`

`sealed record` com propriedades `init` anuláveis, **nesta ordem**, que é a ordem em que são escritas no JSON:

| Propriedade | Tipo | Campo JSON | Uso |
| --- | --- | --- | --- |
| `IdProposta` | `string?` | `idProposta` | Correlação (specs 07 a 09) |
| `Topico` | `string?` | `topico` | Origem da mensagem |
| `Particao` | `int?` | `particao` | Origem da mensagem |
| `Offset` | `long?` | `offset` | Origem da mensagem |
| `Quantidade` | `int?` | `quantidade` | Tamanho do lote |
| `Acao` | `string?` | `acao` | Ação do `DecisorReprocessamento` (spec 07) |
| `Decisao` | `string?` | `decisao` | `APROVADA` ou `REPROVADA` (spec 07) |
| `Status` | `string?` | `status` | Status da proposta (specs 07 e 09) |
| `DuracaoMs` | `long?` | `duracaoMs` | Duração de uma operação |
| `Motivo` | `string?` | `motivo` | Explicação curta, passada pelo `SanitizadorTexto` |

Um teste de reflexão garante que `CamposLog` tem **exatamente** essas propriedades (RN-04).

### 4.4 `IRegistroLog` e `RegistroLogJson`

```csharp
public interface IRegistroLog
{
    void Informacao(string evento, string mensagem, CamposLog? campos = null);
    void Aviso(string evento, string mensagem, CamposLog? campos = null);
    void Erro(string evento, string mensagem, Exception? excecao = null, CamposLog? campos = null);
}
```

`RegistroLogJson` é `sealed` e implementa `IRegistroLog`. O construtor recebe `(string servico, string idRequisicao, Action<string> escrever, TimeProvider tempo)`. Ele é criado **por invocação**, porque o `idRequisicao` e o `ILambdaLogger` mudam a cada uma.

Ordem dos campos na linha:

| # | Campo | Origem | Sempre presente? |
| --- | --- | --- | --- |
| 1 | `dataHora` | `tempo.GetUtcNow()`, formatada como na RN-10 | sim |
| 2 | `nivel` | `INFO`, `WARN` ou `ERROR` | sim |
| 3 | `servico` | construtor | sim |
| 4 | `evento` | parâmetro | sim |
| 5 | `mensagem` | parâmetro, sanitizado | sim |
| 6 | `idRequisicao` | construtor | sim |
| 7 a 16 | campos de `CamposLog` | na ordem da tabela 4.3 | só os preenchidos |
| 17 | `erroTipo` | `excecao.GetType().FullName` | só em `Erro` com exceção |
| 18 | `erroMensagem` | `excecao.Message`, sanitizada | idem |
| 19 | `erroPilha` | `excecao.ToString()`, sanitizado | idem |

- A linha é montada com `Utf8JsonWriter`, sem indentação e sem reflexão, o que é compatível com Native AOT. O escape padrão do `System.Text.Json` garante que aspas, quebras de linha e caracteres de controle não quebrem a linha (EC-06).
- `servico`, `idRequisicao`, `evento` ou `mensagem` nulos geram `ArgumentNullException`: são erros de programação, não de conteúdo.
- O registro não captura exceções de `escrever`.

### 4.5 `ServicoLog`

Classe `static` com `string Ler(Func<string, string?> lerVariavel)`. Lê `AWS_LAMBDA_FUNCTION_NAME` e, se a variável estiver ausente ou vazia, lança `InvalidOperationException` com o nome dela. Segue o mesmo padrão do `ConfiguracaoMongo` (spec 04): os testes passam um dicionário, e não as variáveis reais.

### 4.6 Lambdas acionadas por Kafka

Vale para `processador-proposta` e `despachante-notificacao`:

- **Dois construtores** (spec 00, seção 4.4):
  - `Function()`: `this(ServicoLog.Ler(Environment.GetEnvironmentVariable), TimeProvider.System)`;
  - `Function(string servico, TimeProvider tempo)`: guarda os dois em campos.
- **Handler:**
  1. guarda `tempo.GetTimestamp()`;
  2. cria `new RegistroLogJson(servico, contexto.AwsRequestId, contexto.Logger.LogLine, tempo)`;
  3. para cada registro: `Informacao(EventosLog.RegistroRecebido, "registro recebido", new CamposLog { Topico, Particao, Offset })`;
  4. no fim: `Informacao(EventosLog.LoteProcessado, "lote com <n> registro(s)", new CamposLog { Quantidade = n, DuracaoMs = (long)tempo.GetElapsedTime(inicio).TotalMilliseconds })`;
  5. devolve `"<servico>: lote com <n> registro(s)"`, igual à spec 03.

  O texto devolvido usa o nome fixo da Lambda (`processador-proposta` ou `despachante-notificacao`), e não a variável, para não mudar o contrato da spec 03.

### 4.7 Instruções do Copilot

Em `.github/instructions/csharp-lambda.instructions.md`, a seção "Erros e logs" fica assim:

```markdown
## Erros e logs

- Use exceções de domínio específicas, herdando de `MotorCreditoException`.
- Nunca capture uma exceção sem registrar em log ou relançar.
- Registre logs com `RegistroLogJson` (spec 05), criado uma vez por invocação, com um código de `EventosLog` e os campos de `CamposLog`. Não use `Console`, `LogInformation` nem interpolação de objetos inteiros.
- Nunca registre chave, valor ou payload de mensagem, nem o CPF, mesmo mascarado.
- Para mostrar o CPF numa resposta, use `MascaraCpf.Mascarar`.
```

### 4.8 README

Na seção 5, o item "Dados sensíveis" passa a ser:

> **Dados sensíveis e logs:** o CPF nunca aparece em logs, em linha com a LGPD. Na consulta, ele aparece mascarado (`***.456.789-**`). Os logs são JSON, um por linha, com `servico`, `evento`, `idRequisicao` e `idProposta` para correlação.

Nenhuma seção é renumerada.

---

## 5. Testes

### 5.1 Unitários — `MotorCredito.Dominio.Tests`

| Teste | Classe | Cobre |
| --- | --- | --- |
| `Deve_mostrar_so_digitos_do_meio_Quando_cpf_tem_onze_digitos` (`[Theory]`: `12345678901` → `***.456.789-**`; `00000000000` → `***.000.000-**`) | `MascaraCpfTests` | RN-01, CA-02 |
| `Deve_devolver_mascara_fixa_Quando_cpf_e_invalido` (`[Theory]`: `null`, vazio, 10 dígitos, 12 dígitos, `123.456.789-01`, com letra, com espaço, dígitos arábicos) | `MascaraCpfTests` | RN-01, CA-02, EC-01, EC-02, EC-03 |
| `Deve_mascarar_cpf_Quando_texto_contem_cpf` (`[Theory]`: só os dígitos, formatado, no meio de uma frase, duas ocorrências) | `SanitizadorTextoTests` | RN-02, CA-03, EC-04 |
| `Deve_manter_texto_Quando_sequencia_nao_tem_forma_de_cpf` (`[Theory]`: 10 dígitos, 12 dígitos, 13 dígitos, texto sem número) | `SanitizadorTextoTests` | RN-02, CA-03, EC-05 |
| `Deve_devolver_vazio_Quando_texto_e_nulo` | `SanitizadorTextoTests` | RN-02 |
| `Deve_escrever_uma_linha_json_com_campos_fixos_na_ordem_Quando_informacao_e_registrada` | `RegistroLogJsonTests` | RN-03, RN-05, RN-10, CA-04 |
| `Deve_escrever_nivel_do_contrato_Quando_nivel_e_usado` (`[Theory]`: `Informacao` → `INFO`, `Aviso` → `WARN`, `Erro` → `ERROR`) | `RegistroLogJsonTests` | RN-06 |
| `Deve_omitir_campos_nulos_Quando_campos_sao_parciais_ou_ausentes` | `RegistroLogJsonTests` | RN-03, EC-08 |
| `Deve_escrever_campos_na_ordem_da_tabela_Quando_todos_estao_preenchidos` | `RegistroLogJsonTests` | RN-04, CA-04 |
| `Deve_mascarar_cpf_Quando_mensagem_ou_motivo_contem_cpf` | `RegistroLogJsonTests` | RN-09, CA-04 |
| `Deve_manter_identificadores_como_estao_Quando_idProposta_tem_onze_digitos` | `RegistroLogJsonTests` | RN-09, EC-10 |
| `Deve_registrar_tipo_mensagem_e_pilha_sem_cpf_Quando_erro_tem_excecao_interna_com_cpf` | `RegistroLogJsonTests` | RN-08, CA-04, EC-07 |
| `Deve_manter_uma_unica_linha_Quando_mensagem_tem_aspas_e_quebra_de_linha` | `RegistroLogJsonTests` | RN-03, EC-06 |
| `Deve_lancar_ArgumentNull_Quando_evento_ou_mensagem_e_nulo` (`[Theory]`, 2 casos) | `RegistroLogJsonTests` | RN-03 |
| `Deve_ter_apenas_os_campos_permitidos_Quando_CamposLog_e_inspecionado` (reflexão) | `CamposLogTests` | RN-04 |
| `Deve_seguir_o_formato_do_catalogo_Quando_constante_de_EventosLog_e_lida` (reflexão, padrão `^[a-z]+(\.[a-z]+)+$`) | `EventosLogTests` | RN-07 |
| `Deve_ler_nome_do_servico_Quando_variavel_existe` | `ServicoLogTests` | RN-05 |
| `Deve_lancar_com_nome_da_variavel_Quando_variavel_falta` (`[Theory]`: ausente, vazia) | `ServicoLogTests` | RN-05, EC-09 |

O tempo dos testes do `RegistroLogJson` vem de `Substitute.For<TimeProvider>()` com `GetUtcNow().Returns(...)`, e a saída é capturada por uma `Action<string>` que guarda as linhas numa lista.

### 5.2 Unitários — Lambdas

Em cada projeto, `MotorCredito.Lambda.ProcessadorProposta.Tests` e `MotorCredito.Lambda.DespachanteNotificacao.Tests`:

- Os testes da spec 03 mantêm os nomes e o que cobrem, mas passam a usar `new Function("<nome>", tempoFalso)` e a verificar as linhas JSON recebidas por `ILambdaLogger.LogLine`, e não mais `LogInformation`.
- Entram mais dois testes:

| Teste | Cobre |
| --- | --- |
| `Deve_registrar_eventos_json_com_correlacao_Quando_lote_e_processado` (um `registro.recebido` por registro e um `lote.processado` com `quantidade`; todas as linhas com `servico` e `idRequisicao` iguais ao `AwsRequestId`) | RN-05, RN-07, RN-12, CA-05 |
| `Deve_nao_chamar_LogInformation_Quando_lote_e_processado` (`logger.DidNotReceiveWithAnyArgs().LogInformation(...)`) | RN-12 |

Dois testes da spec 03 continuam valendo e passam a cobrir também itens desta spec:
- `Deve_nao_registrar_chave_nem_valor_Quando_registro_e_recebido` cobre a RN-04;
- `Deve_retornar_zero_registros_Quando_lote_nao_tem_registros` cobre o EC-11, verificando que sai só o `lote.processado`, com `quantidade` igual a `0`.

### 5.3 Arquitetura

O teste existente `Deve_nao_referenciar_nenhum_projeto_nem_pacote_Quando_projeto_e_Dominio` continua passando e cobre a RN-11 e o CA-01: o domínio segue sem pacotes. O teste da solution continua esperando 15 projetos.

### 5.4 Verificações manuais

Rodar na ordem, na raiz do repositório, com o `.env` preenchido e o Docker aberto.

| ID | Comando | Resultado esperado | Cobre |
| --- | --- | --- | --- |
| VM-01 | `./scripts/empacotar-lambdas.sh > /dev/null && docker compose up -d --build --wait; echo $?` | `0` | CA-05 |
| VM-02 | `./scripts/publicar-evento-teste.sh --id PROP-VM05-1; sleep 30; ./scripts/aws-local.sh logs tail /aws/lambda/processador-proposta --since 10m --format short \| grep -o '{.*}' \| python3 -c 'import sys,json; [print(d["nivel"], d["servico"], d["evento"], d.get("topico"), d.get("quantidade"), "idRequisicao" in d) for d in map(json.loads, sys.stdin)]'` | Uma linha `INFO processador-proposta registro.recebido credito.propostas.recebidas None True` e uma `INFO processador-proposta lote.processado None 1 True`. O Python não acusa erro de JSON. | RN-03, RN-05, RN-12, CA-05 |
| VM-03 | O mesmo da VM-02 com `--avaliada --id PROP-VM05-2` e o log de `/aws/lambda/despachante-notificacao` | As mesmas duas linhas, com `despachante-notificacao` e o tópico de avaliadas | RN-12, CA-05 |
| VM-04 | `for g in processador-proposta despachante-notificacao; do ./scripts/aws-local.sh logs tail /aws/lambda/$g --since 30m \| grep -c 12345678901; done; docker compose logs poller \| grep -c 12345678901` | Três linhas com `0` | RN-04, CA-06 |
| VM-05 | `docker compose down` | Ambiente desligado | — |
| VM-06 | Ler a seção 5 do README e a seção "Erros e logs" das instruções do Copilot | Conforme as seções 4.7 e 4.8 | CA-07 |

---

## 6. Critérios de Aceitação (CA)

- **CA-01** — `dotnet build` termina sem erros e sem warnings, `dotnet test` passa, e a solution continua com 15 projetos.
- **CA-02** — `MascaraCpf.Mascarar` devolve `***.456.789-**` para `12345678901` e a máscara fixa para qualquer entrada inválida, sem lançar exceção.
- **CA-03** — `SanitizadorTexto.Sanitizar` mascara CPF com ou sem pontuação no meio de qualquer texto e não altera sequências de outro tamanho.
- **CA-04** — `RegistroLogJson` escreve uma linha JSON por evento, com os campos e a ordem da seção 4.4, sem campos nulos e sem CPF, inclusive em erros.
- **CA-05** — No LocalStack, o `processador-proposta` e o `despachante-notificacao` escrevem logs JSON válidos com `servico`, `evento` e `idRequisicao`.
- **CA-06** — Depois de publicar eventos com o CPF de teste, nenhum log das Lambdas nem do *poller* contém esse CPF.
- **CA-07** — As instruções do Copilot e a seção 5 do README refletem as seções 4.7 e 4.8.

---

## 7. Non-Goals

- **Poller.** O formato de log do *poller* não muda: ele não referencia o domínio (spec 03, RN-16) e só existe no ambiente local.
- **Motor e consulta.** O `motor-regras-score` e o `consulta-proposta` passam a registrar log nas specs 06 e 09.
- **Métricas e rastreamento.** Não há métricas (CloudWatch EMF), X-Ray, OpenTelemetry nem *dashboards*.
- **Powertools e `Microsoft.Extensions.Logging`.** Não são adotados. O registro de log próprio é pequeno, não acrescenta pacotes, mantém o conjunto de campos fechado (RN-04) e serve ao objetivo de estudo. O AWS Lambda Powertools fica como evolução, se o projeto for para a AWS.
- **Formato JSON nativo da Lambda.** Não se configura `LoggingConfig`/`LogFormat=JSON` na função; o JSON é escrito pela aplicação.
- **Retenção, envio ou filtro de logs** fora do que o LocalStack já faz.
- **Máscara de outros dados pessoais** (nome, e-mail, telefone): os contratos da spec 02 não têm esses campos.
- **Validação do dígito verificador** do CPF na máscara.

---

## 8. Edge Cases

- **EC-01 — CPF `null` ou vazio.** A máscara devolve `***.***.***-**`.
- **EC-02 — CPF com pontuação ou com tamanho diferente de 11.** A máscara devolve `***.***.***-**`, sem mostrar dígito nenhum da entrada: um valor fora do padrão pode nem ser um CPF.
- **EC-03 — CPF com dígitos não ASCII** (por exemplo, arábicos). A máscara devolve a máscara fixa, e o sanitizador não reconhece a sequência, porque usa `[0-9]`. Esses valores já são recusados na entrada pela spec 02 (EC-19).
- **EC-04 — Texto com um ou mais CPFs, com ou sem pontuação.** Todos são trocados pela máscara fixa.
- **EC-05 — Números com 10 dígitos ou menos, ou com 12 ou mais** (timestamps, offsets grandes). Ficam como estão. Um número qualquer com exatamente 11 dígitos é mascarado, mesmo que não seja CPF; o falso positivo é aceito.
- **EC-06 — Mensagem com aspas, barra invertida, quebra de linha ou acentos.** O JSON escapa esses caracteres, e o evento continua numa única linha válida.
- **EC-07 — Exceção com exceção interna cuja mensagem contém CPF.** `erroMensagem` e `erroPilha` saem mascarados.
- **EC-08 — `CamposLog` nulo ou com todos os campos nulos.** A linha sai só com os 6 campos fixos.
- **EC-09 — `AWS_LAMBDA_FUNCTION_NAME` ausente.** O construtor sem parâmetros falha no *cold start*, com a mensagem citando a variável. Na Lambda real e no LocalStack, o runtime sempre define essa variável.
- **EC-10 — `idProposta` com 11 dígitos.** Como é um identificador, ele é escrito como está, para não quebrar a correlação. Usar o CPF como `idProposta` é proibido pelo processo, mas a spec 02 não tem como impedir isso; fica registrado aqui.
- **EC-11 — Lote sem registros.** Só o evento `lote.processado`, com `quantidade` igual a `0`.