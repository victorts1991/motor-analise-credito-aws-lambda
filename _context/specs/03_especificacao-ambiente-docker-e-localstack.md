# Spec 03 — Ambiente Docker e LocalStack

- **Status:** Implementada
- **Objetivo:** subir Kafka, MongoDB, AKHQ, LocalStack e o *poller* com um único `docker compose up` e criar no LocalStack as quatro Lambdas e a Function URL. O *poller* faz, no ambiente local, o papel do Event Source Mapping (ESM): lê os tópicos e entrega as mensagens às Lambdas no formato `KafkaEvent`. Também cria os scripts de apoio para publicar eventos de teste e para usar o AWS CLI contra o LocalStack.
- **Depende de:** [Spec 00](./00_especificacao-constituicao-e-convencoes.md), [Spec 01](./01_especificacao-estrutura-da-solution-e-empacotamento-dotnet.md), [Spec 02](./02_especificacao-contratos-de-eventos-e-modelo-de-dados.md), [ADR 0001](../../docs/adr/0001-invocacao-sincrona-entre-lambdas.md), [ADR 0002](../../docs/adr/0002-runtime-dotnet10-gerenciado-vs-native-aot.md), [ADR 0003](../../docs/adr/0003-emulador-local-localstack.md), [ADR 0004](../../docs/adr/0004-idempotencia-e-publicacao-no-kafka.md)

> **Revisão 2 (2026-11-29).** A prova da revisão 1 mostrou que o LocalStack `2026.10.8`, com a licença gratuita, não cria ESM com Kafka *self-managed*:
>
> - **Variante A:** `InvalidParameterValueException: Required 'sourceAccessConfigurations' parameter is missing`.
> - **Variante B:** `NotImplemented: Unsupported event source mapping source service`.
>
> Pelo EC-02, ativa-se o plano B da ADR 0003: um *poller* em .NET no lugar do ESM. Os itens que mudaram estão marcados com *(revisado)*. Os removidos estão riscados, com o motivo. Os identificadores não foram renumerados.

---

## 1. Regras de Negócio (RN)

- **RN-01 — Um comando sobe tudo.** *(revisado)* `docker compose up -d --build --wait` sobe todos os serviços da seção 4.1 e gera a imagem do *poller*, se for preciso. O comando só termina com sucesso quando os tópicos e os recursos do LocalStack já existem e o *poller* está rodando. Se qualquer etapa falhar, termina com código de saída diferente de zero.
- **RN-02 — Configuração só pelo `.env`.** O `docker-compose.yml`, os scripts e o *poller* leem do `.env` todos os endpoints, credenciais e nomes de tópicos, coleções, banco, funções e grupos de consumidores. O `.env.example` documenta cada variável com um comentário. Nenhum desses valores fica fixo no compose, nos scripts ou no código (spec 00, RN-07). Os itens abaixo são da infraestrutura, não da aplicação, e por isso podem ficar fixos:
  - tags das imagens;
  - portas;
  - nome do projeto e da rede;
  - os parâmetros da tabela 4.6.2.
- **RN-03 — Token do LocalStack protegido.** *(revisado)*
  - O valor de `LOCALSTACK_AUTH_TOKEN` fica só no `.env`. No `.env.example`, a variável existe com valor vazio.
  - O compose não sobe se o token estiver vazio ou ausente.
  - Nenhum script e nenhum serviço imprime o token, registra o token em log ou repassa o token para as Lambdas ou para o *poller*.
  - O `.dockerignore` tira o `.env` do contexto de build, para que ele nunca entre numa imagem.
  - Nenhuma verificação desta spec usa comandos que mostram variáveis de ambiente resolvidas, como `docker compose config`, `docker inspect`, `env` ou `printenv`.
- **RN-04 — Tópicos criados de forma explícita.** O serviço `kafka-init` cria os dois tópicos, com o número de partições de `KAFKA_PARTICOES_POR_TOPICO` e fator de replicação 1. O broker não cria tópicos automaticamente, para que um nome de tópico errado gere erro em vez de criar um tópico novo.
- **RN-05 — Lambdas criadas a partir de `dist/`.** O script de inicialização do LocalStack cria as quatro Lambdas a partir dos ZIPs gerados pela spec 01. Cada Lambda é criada com:
  - runtime `dotnet10`;
  - a arquitetura definida em `LAMBDA_ARCHITECTURE`;
  - o handler da tabela 4.4 da spec 01;
  - os parâmetros e as variáveis de ambiente da seção 4.6.

  Se algum ZIP estiver faltando, o script para e mostra uma mensagem pedindo para rodar o empacotamento.
- **RN-06 — Gatilhos.** *(revisado)*
  - O *poller* entrega as mensagens do tópico de propostas recebidas ao `processador-proposta`, e as do tópico de propostas avaliadas ao `despachante-notificacao` (RN-14).
  - O `consulta-proposta` tem uma Function URL com `AuthType` `NONE`; a autenticação está fora do escopo (seção 13 do README).
  - O `motor-regras-score` não tem gatilho: ele só é chamado por invocação direta (ADR 0001).
  - Nenhum ESM é criado no LocalStack.
- ~~**RN-07 — Prova do ESM antes de fechar a spec.**~~ Removida na revisão 2: a prova foi feita, e o ESM não está disponível no plano usado (ADR 0005). A prova do *poller* está na RN-15.
- **RN-08 — Esqueleto das Lambdas acionadas por Kafka.** O `processador-proposta` e o `despachante-notificacao` recebem um `KafkaEvent`. Para cada registro do lote, a Lambda registra em log só o tópico, a partição e o offset, e devolve a quantidade de registros.
  - A Lambda nunca registra em log a chave nem o valor da mensagem, porque o valor contém o CPF (spec 00, RN-06).
  - A Lambda ainda não decodifica nem valida o payload; isso fica para as specs 07 e 08.
  - Para essas duas Lambdas, esta regra substitui a RN-06 da spec 01. O `motor-regras-score` e o `consulta-proposta` continuam iguais.
- **RN-09 — Linha de comando contra o LocalStack.**
  - Na máquina de quem roda o projeto, o acesso é feito pelo `scripts/aws-local.sh`, que chama o AWS CLI v2 com o endpoint, a região e as credenciais do `.env`.
  - Dentro do container do LocalStack, o script de inicialização usa o `awslocal` que já vem na imagem.
  - Não é preciso instalar o `lstk` nem o `awslocal` na máquina.
  - A ADR 0005 registra essa decisão.
- **RN-10 — Credenciais isoladas.** O `aws-local.sh` usa as credenciais fictícias do `.env` só no próprio processo. Ele ignora as credenciais AWS reais da sessão (`AWS_PROFILE`, `AWS_DEFAULT_PROFILE`, `AWS_SESSION_TOKEN`) e sempre passa o endpoint do LocalStack, para que nenhum comando chegue a uma conta AWS real.
- **RN-11 — Eventos de teste por script.** O `scripts/publicar-evento-teste.sh` publica mensagens com chave igual ao `idProposta`, usando o produtor que já existe no container `kafka`; não é preciso instalar nada na máquina. Os eventos válidos seguem os contratos da spec 02 e usam um CPF fictício.
- **RN-12 — Scripts portáveis.** Os scripts que rodam na máquina são compatíveis com o bash 3.2 do macOS e seguem o padrão da seção 4.8 da spec 01: `set -euo pipefail` e a raiz do repositório calculada a partir da localização do próprio script. Todos os `.sh` do repositório:
  - têm fim de linha LF, garantido pelo `.gitattributes`;
  - têm permissão de execução.
- **RN-13 — Portas só no localhost.** As portas publicadas (`4566`, `8080` e `27017`) ficam presas a `127.0.0.1`. O Kafka e o *poller* não publicam porta para a máquina. O MongoDB roda sem autenticação e, por isso, não fica acessível fora da máquina.
- **RN-14 — Poller no lugar do ESM.** O serviço `poller` roda o projeto `MotorCredito.Poller`, um console .NET. Para cada par tópico → função da tabela 4.13.1, ele:
  1. lê o tópico com um grupo de consumidores próprio;
  2. junta as mensagens em lotes;
  3. invoca a Lambda de forma síncrona (`RequestResponse`) com um `KafkaEvent` no mesmo formato que o ESM da AWS entrega (seção 4.13.3).

  O código das Lambdas não sabe se quem chamou foi o ESM ou o *poller*.
- **RN-15 — Entrega pelo menos uma vez.** O *poller* só confirma os offsets de um lote no Kafka depois que a Lambda responde sem `FunctionError`.
  - Se a invocação falhar (`FunctionError`, erro HTTP ou exceção), o *poller* não confirma nada, volta cada partição para o primeiro offset do lote, espera `POLLER_ESPERA_NOVA_TENTATIVA_MS` e tenta o mesmo lote de novo.
  - A ordem dentro de cada partição é mantida.
  - É o mesmo comportamento do ESM com Kafka sem destino de falha. A idempotência necessária para isso fica na ADR 0004.
- **RN-16 — Projeto do poller isolado.** O `MotorCredito.Poller` não referencia nenhum projeto da solution, e nenhum projeto referencia o *poller*. Ele usa só os pacotes `Confluent.Kafka`, `AWSSDK.Lambda`, `Amazon.Lambda.KafkaEvents` e `Amazon.Lambda.Serialization.SystemTextJson`. A solution passa a ter **14 projetos**: 7 em `src/` e 7 em `tests/`, contando com o `MotorCredito.Poller.Tests`.
- **RN-17 — Logs do poller sem dados da mensagem.** O *poller* registra o tópico, a partição, a faixa de offsets, a quantidade de mensagens, a função e o resultado. Ele nunca registra a chave, o valor ou o payload de erro da Lambda, que pode repetir dados da mensagem.

---

## 2. Comportamento Esperado

### 2.1 Para quem usa o projeto *(revisado)*

1. Copia o `.env.example` para `.env` e preenche o `LOCALSTACK_AUTH_TOKEN`.
2. Roda `./scripts/empacotar-lambdas.sh`, que gera os quatro ZIPs em `dist/` (spec 01).
3. Roda `docker compose up -d --build --wait`, que executa, nesta ordem:
   1. o `kafka` sobe e fica saudável;
   2. o `kafka-init` cria os dois tópicos e termina com código `0`;
   3. o `mongodb` sobe e fica saudável;
   4. o `akhq` sobe em `http://localhost:8080`;
   5. o `localstack` sobe e roda o script de `ready.d`, que:
      1. cria a role;
      2. cria as quatro Lambdas e espera todas ficarem ativas;
      3. cria a Function URL;
      4. mostra um resumo.

      O `localstack` só fica saudável depois que esse script termina com sucesso.
   6. o `poller` sobe e começa a ler os dois tópicos.
4. Roda `./scripts/aws-local.sh lambda list-functions` e vê as quatro Lambdas.
5. Roda `./scripts/publicar-evento-teste.sh`. Em poucos segundos:
   - o log do `poller` mostra o lote entregue;
   - o log do `processador-proposta` mostra o lote recebido.
6. Depois de mudar o código:
   - das Lambdas: empacota de novo e roda `docker compose up -d --force-recreate --wait localstack`;
   - do *poller*: roda `docker compose up -d --build --wait poller`.
7. Para desligar, roda `docker compose down`. Como não há volumes, nada é guardado: a próxima subida começa vazia, inclusive os tópicos e os offsets.

### 2.2 Ordem de trabalho para quem implementa *(revisado)*

1. Implementar as diferenças da revisão 2 (seção 3), sem refazer o que já está certo na branch.
2. Rodar `dotnet build` e `dotnet test` (etapa 5 do prompt `implementar-especificacao`).
3. **Parar** e pedir para a pessoa rodar as verificações manuais da seção 5.2, na ordem. Quem roda as VMs é a pessoa, porque elas usam o `.env` com o token real.
4. Se alguma VM falhar, corrigir e pedir para repetir a partir da VM que falhou.
5. Só fechar a spec (etapa 6 do prompt) depois que a pessoa confirmar que todas as VMs passaram.

---

## 3. Arquivos e Onde Alterar *(revisado)*

### 3.1 Já criados na revisão 1 e mantidos

| Arquivo | Muda na revisão 2? |
| --- | --- |
| `.gitattributes` | não |
| `infra/kafka/criar-topicos.sh` | não |
| `scripts/aws-local.sh` | não |
| `src/MotorCredito.Lambda.ProcessadorProposta/` e `src/MotorCredito.Lambda.DespachanteNotificacao/` (handlers e `.csproj`) | não |
| `tests/MotorCredito.Lambda.ProcessadorProposta.Tests/FunctionTests.cs` e `tests/MotorCredito.Lambda.DespachanteNotificacao.Tests/FunctionTests.cs` | não |
| `docker-compose.yml` | **sim:** novo serviço `poller` (seção 4.13.6) |
| `.env.example` | **sim:** bloco do *poller* (seção 4.3) |
| `infra/localstack/init/ready.d/01-criar-recursos.sh` | **sim:** deixa de criar ESMs (seção 4.6.4) |
| `scripts/publicar-evento-teste.sh` | **sim:** troca `--property` por `--reader-property` (seção 4.9) |
| `Directory.Packages.props` | **sim:** inclui `Confluent.Kafka` e `AWSSDK.Lambda` |
| `README.md` | **sim:** seção 4.12 revisada |

### 3.2 Novos na revisão 2

| Arquivo | Ação | O que muda |
| --- | --- | --- |
| `.dockerignore` | criar | Tira do contexto de build `.env`, `.git`, `dist/`, `**/bin/`, `**/obj/` e `**/TestResults/` |
| `src/MotorCredito.Poller/MotorCredito.Poller.csproj` | criar | Console (`OutputType` `Exe`), com os pacotes da RN-16 |
| `src/MotorCredito.Poller/Program.cs` | criar | Composição e ciclo de vida (seção 4.13.2) |
| `src/MotorCredito.Poller/Configuracao/` | criar | `ConfiguracaoPoller`, `Mapeamento` |
| `src/MotorCredito.Poller/Eventos/` | criar | `MensagemConsumida`, `MontadorKafkaEvent` |
| `src/MotorCredito.Poller/Invocacao/` | criar | `IInvocadorLambda`, `InvocadorLambda`, `ResultadoInvocacao` |
| `src/MotorCredito.Poller/Consumo/` | criar | `ConsumidorTopico` |
| `src/MotorCredito.Poller/Registro/` | criar | `IRegistroPoller`, `RegistroPollerConsole` |
| `src/MotorCredito.Poller/Dockerfile` | criar | Build em duas etapas (seção 4.13.6) |
| `tests/MotorCredito.Poller.Tests/` | criar | Projeto de teste e os testes da seção 5.1 |
| `MotorAnaliseCredito.slnx` | alterar | Inclui os dois projetos novos |
| `tests/MotorCredito.Arquitetura.Tests/SolutionTests.cs` | alterar | Espera 14 projetos (7 + 7) |
| `tests/MotorCredito.Arquitetura.Tests/ReferenciasEntreProjetosTests.cs` | alterar | Regras do *poller* (seção 5.1) |
| `_context/specs/00_especificacao-constituicao-e-convencoes.md` | alterar | Seção 4.14 desta spec |
| `.github/instructions/csharp-lambda.instructions.md` | alterar | Seção 4.15 desta spec |
| `docs/adr/0005-poller-no-lugar-do-esm-e-cli-dos-scripts.md` | criar | Seção 4.11 |
| `docs/adr/0003-emulador-local-localstack.md` | alterar | Só a linha de status (seção 4.11) |

**Não mudam:** o `motor-regras-score`, o `consulta-proposta` e seus testes; o domínio; o `scripts/empacotar-lambdas.sh`; o `.gitignore`. As specs 01 e 02 também não mudam: os números de projetos citados nelas são históricos.

---

## 4. Implementação Detalhada

### 4.1 Serviços do `docker-compose.yml` *(revisado)*

| Serviço | Imagem | Porta na máquina | Fica pronto quando | Depende de |
| --- | --- | --- | --- | --- |
| `kafka` | `apache/kafka` | nenhuma | O próprio CLI do Kafka responde ao broker (healthcheck) | — |
| `kafka-init` | a mesma imagem do `kafka` | nenhuma | Termina com código `0` | `kafka` saudável |
| `mongodb` | `mongo` | `127.0.0.1:27017` | O `mongosh` responde a um `ping` (healthcheck) | — |
| `akhq` | `tchiotludo/akhq` | `127.0.0.1:8080` | O container está rodando | `kafka` saudável |
| `localstack` | `localstack/localstack` | `127.0.0.1:4566` | O script de `ready.d` terminou com sucesso (healthcheck, seção 4.6.4) | `kafka-init` concluído com sucesso, `mongodb` saudável |
| `poller` | gerada pelo `src/MotorCredito.Poller/Dockerfile` | nenhuma | O container está rodando | `localstack` saudável |

- Toda imagem usa uma **tag fixa**, nunca `latest`. As tags escolhidas na revisão 1 continuam as mesmas.
- As imagens base do *poller* usam a tag `10.0`, alinhada ao SDK fixado no `global.json`.
- Nenhum serviço usa volume nomeado nem volume de dados.

### 4.2 Projeto e rede

- O compose define `name: motor-credito` no topo.
- A rede padrão se chama `motor-credito`, com nome fixo. Os containers das Lambdas, criados pelo LocalStack, entram nessa rede pela variável `LAMBDA_DOCKER_NETWORK`. É assim que eles resolvem `kafka` e `mongodb`.

### 4.3 `.env.example` *(revisado)*

Fica igual ao da revisão 1, com este bloco acrescentado no fim:

```text
# --- Poller (faz o papel do ESM no ambiente local; ADR 0005) ---
# Endpoint do LocalStack dentro da rede do compose
POLLER_LAMBDA_ENDPOINT=http://localstack:4566
# Grupos de consumidores do Kafka, um por Lambda
POLLER_GRUPO_PROCESSADOR_PROPOSTA=poller-processador-proposta
POLLER_GRUPO_DESPACHANTE_NOTIFICACAO=poller-despachante-notificacao
# Máximo de mensagens por lote (equivale ao BatchSize do ESM)
POLLER_TAMANHO_LOTE=10
# Tempo máximo, em milissegundos, esperando o lote encher
POLLER_JANELA_LOTE_MS=500
# Espera, em milissegundos, antes de tentar de novo um lote que falhou
POLLER_ESPERA_NOVA_TENTATIVA_MS=5000
```

As regras do compose continuam as mesmas: toda variável é obrigatória com `${VARIAVEL:?mensagem}`. A única exceção é `LAMBDA_ARCHITECTURE`.

### 4.4 Kafka em modo KRaft

| Configuração | Valor |
| --- | --- |
| Papéis do nó | `broker,controller`, com um único nó (id `1`) |
| Listener interno | Nome `INTERNO`, porta `9092`, `PLAINTEXT`. É anunciado como `INTERNO://` seguido do valor de `KAFKA_BOOTSTRAP_SERVERS`. |
| Listener do controller | Nome `CONTROLLER`, porta `9093` |
| Listener entre brokers | `INTERNO` |
| Criação automática de tópicos | Desligada (RN-04) |
| Fator de replicação dos tópicos internos | `1` (offsets e transações) |
| Atraso inicial de rebalance do grupo | `0` |

O AKHQ se conecta ao broker por `KAFKA_BOOTSTRAP_SERVERS`, em uma conexão chamada `motor-credito`.

### 4.5 `infra/kafka/criar-topicos.sh` e serviço `kafka-init`

Sem mudança na revisão 2.

- O arquivo é montado somente leitura no `kafka-init` e roda com o `kafka-topics.sh` da própria imagem.
- Para cada tópico, o script roda o comando de criação com `--if-not-exists`, `--partitions` com o valor de `KAFKA_PARTICOES_POR_TOPICO` e `--replication-factor 1`.
- Ao final, mostra a descrição dos dois tópicos.
- Se uma variável estiver faltando ou se qualquer comando falhar, o script termina com código diferente de zero.

### 4.6 LocalStack e `01-criar-recursos.sh`

#### 4.6.1 Serviço `localstack`

Sem mudança na revisão 2.

- **Variáveis de ambiente:**
  - `LOCALSTACK_AUTH_TOKEN` e `AWS_DEFAULT_REGION`;
  - `LAMBDA_DOCKER_NETWORK=motor-credito`;
  - as variáveis que o script de inicialização usa.
- **Volumes:**
  - o socket do Docker;
  - `./infra/localstack/init/ready.d` em `/etc/localstack/init/ready.d`, somente leitura;
  - `./dist` em `/opt/motor-credito/dist`, somente leitura.

#### 4.6.2 Parâmetros fixos das Lambdas

| Função (variável) | ZIP | Timeout | Memória |
| --- | --- | --- | --- |
| `FUNCAO_MOTOR_REGRAS_SCORE` | `motor-regras-score.zip` | 15 s | 512 MB |
| `FUNCAO_PROCESSADOR_PROPOSTA` | `processador-proposta.zip` | 60 s | 512 MB |
| `FUNCAO_DESPACHANTE_NOTIFICACAO` | `despachante-notificacao.zip` | 30 s | 512 MB |
| `FUNCAO_CONSULTA_PROPOSTA` | `consulta-proposta.zip` | 15 s | 512 MB |

O timeout do processador é maior que o do motor, somado à latência da chamada (ADR 0001, item 4). Os valores são altos porque o *cold start* do .NET no LocalStack é lento.

#### 4.6.3 Variáveis de ambiente de cada Lambda

| Lambda | Variáveis |
| --- | --- |
| `motor-regras-score` | nenhuma |
| `processador-proposta` | `KAFKA_BOOTSTRAP_SERVERS`, `TOPICO_PROPOSTAS_AVALIADAS`, `MONGODB_URI`, `MONGODB_DATABASE`, `COLECAO_PROPOSTAS`, `FUNCAO_MOTOR_REGRAS_SCORE` |
| `despachante-notificacao` | `MONGODB_URI`, `MONGODB_DATABASE`, `COLECAO_AUDITORIA_PROPOSTAS` |
| `consulta-proposta` | `MONGODB_URI`, `MONGODB_DATABASE`, `COLECAO_PROPOSTAS`, `COLECAO_AUDITORIA_PROPOSTAS` |

Nenhuma Lambda recebe `LOCALSTACK_AUTH_TOKEN` nem as credenciais AWS.

#### 4.6.4 Sequência do script *(revisado)*

1. Cabeçalho `#!/usr/bin/env bash` e `set -euo pipefail`. O script não usa `set -x`.
2. Confere se o `awslocal` existe e se as variáveis obrigatórias estão preenchidas. Se faltar alguma, para com uma mensagem que cita o nome da variável, sem mostrar valores.
3. Confere se os quatro ZIPs existem em `/opt/motor-credito/dist`. Se faltar algum, o script para com a mensagem: `Pacote <arquivo> não encontrado. Rode ./scripts/empacotar-lambdas.sh e recrie o container do LocalStack.`
4. Cria a role `motor-credito-lambda` e usa o ARN devolvido.
5. Para cada Lambda da tabela 4.6.2, cria a função com `--zip-file fileb://...` e espera com `lambda wait function-active-v2`.
6. ~~Cria os dois ESMs e espera cada um ficar `Enabled`.~~ Removido na revisão 2. A função `criar_mapeamento`, as variáveis `mapeamento_*` e as linhas de ESM do resumo saem do script.
7. Cria a Function URL do `consulta-proposta` com `--auth-type NONE` e adiciona a permissão `lambda:InvokeFunctionUrl`.
8. Mostra um resumo com o nome de cada função e a Function URL. O resumo nunca inclui variáveis de ambiente.

O healthcheck do `localstack` consulta `/_localstack/init/ready` e só passa quando `completed` é `true` e nenhum script está com estado `ERROR`, `RUNNING` ou `INITIALIZED`. Ele aceita `scripts` como lista ou como dicionário.

O script roda **uma vez** por container do LocalStack.

### 4.7 ~~Criação do ESM: variantes da prova~~

Removida na revisão 2. As duas variantes foram testadas e falharam; os erros estão no topo desta spec e na ADR 0005. As variáveis `KAFKA_ESM_USUARIO` e `KAFKA_ESM_SENHA` não são criadas.

### 4.8 `scripts/aws-local.sh`

Sem mudança na revisão 2. Segue como implementado na revisão 1: exige as variáveis, confere o AWS CLI v2, remove `AWS_PROFILE`, `AWS_DEFAULT_PROFILE` e `AWS_SESSION_TOKEN`, define `AWS_PAGER` vazio e executa `exec aws --endpoint-url "$LOCALSTACK_ENDPOINT" "$@"`.

### 4.9 `scripts/publicar-evento-teste.sh` *(revisado)*

O comportamento é o mesmo da revisão 1 (uso, corpos dos eventos e validações). A única mudança é que o Kafka 4.4 marcou `--property` como obsoleto no `kafka-console-producer.sh`. O script passa a usar `--reader-property parse.key=true` e `--reader-property key.separator='|'`.

### 4.10 Esqueleto das Lambdas acionadas por Kafka

Sem mudança na revisão 2. Assinatura `public string FunctionHandler(KafkaEvent evento, ILambdaContext contexto)`. Para cada registro, registra `<nome-da-funcao>: registro recebido (topico=<topico>, particao=<particao>, offset=<offset>)`. No final, registra e devolve `<nome-da-funcao>: lote com <n> registro(s)`.

### 4.11 ADR 0005 e status da ADR 0003 *(revisado)*

`docs/adr/0005-poller-no-lugar-do-esm-e-cli-dos-scripts.md`, no formato das outras ADRs:

- **Status** `Aceita` e a data da implementação.
- **Contexto:** a prova exigida pela ADR 0003 (item 3) e os dois erros do topo desta spec, com a versão `2026.10.8` e a licença `freemium`.
- **Decisão:**
  1. ativar o plano B da ADR 0003 (item 4), com um *poller* em .NET (RN-14 a RN-17);
  2. a escolha de linha de comando da RN-09.
- **Alternativas consideradas:**

  | Alternativa | Por que não agora |
  | --- | --- |
  | Plano pago do LocalStack | Tem custo e depende de licença; precisa da aprovação do tech lead. |
  | *Poller* em script (`kcat` + AWS CLI) | Controle fraco de lote e de offset, e ensina pouco. |
  | AWS Emulator | Ainda muito novo; não se sabe se cobre Lambda .NET. |
  | `lstk` ou `awslocal` na máquina | O `lstk` exige mais uma instalação e um login; o `awslocal` foi descontinuado. |

- **Consequências:**
  - **positivas:** o fluxo roda sem licença paga, e o formato do evento é o mesmo da AWS;
  - **negativas:** o *poller* não existe na AWS real. Nela, o ESM faz o mesmo papel, com recursos que o *poller* não tem: escala de *pollers*, destino de falha e janela de lote configurável.
- **Quando revisitar:** se o plano do LocalStack mudar, se o AWS Emulator passar a cobrir Lambda e ESM com Kafka, ou antes de levar o fluxo para a AWS.

Na ADR 0003, muda **só** a linha de status:

```text
- **Status:** Aceita, com o plano B ativado pela [ADR 0005](./0005-poller-no-lugar-do-esm-e-cli-dos-scripts.md)
```

No `memory.md`:

- saem as pendências do ESM e da escolha entre `awslocal` e `lstk`;
- entra a pendência `Confirmar se o uso se enquadra no plano Hobby do LocalStack (ADR 0003, item 5)`;
- entra a armadilha `O LocalStack gratuito não cria ESM com Kafka self-managed; o poller faz esse papel (ADR 0005)`.

### 4.12 README *(revisado)*

As seções não são renumeradas. O que já foi aplicado na revisão 1 nas seções 7, 8, 9 e 11 continua, com estas mudanças:

- **Seção 3:** no diagrama, as duas mensagens `entrega o lote (ESM)` passam a ser `entrega o lote (ESM; no ambiente local, o poller)`.
- **Seção 4:** abaixo da tabela, uma frase: no ambiente local, o ESM é substituído pelo serviço `poller`, que entrega o mesmo `KafkaEvent` (ADR 0005).
- **Seção 6:**
  - a linha do LocalStack passa a ser `Emulação local de Lambda, IAM e Function URL`;
  - entra a linha `Poller (.NET)` com `Faz o papel do ESM no ambiente local: lê os tópicos e invoca as Lambdas`.
- **Seção 7:** entra `MotorCredito.Poller/` dentro de `src/`, com o comentário `# faz o papel do ESM no ambiente local`.
- **Seção 9:**
  - **Passo 3:** o comando passa a ser `docker compose up -d --build --wait`. O texto diz que o `poller` entrega as mensagens às Lambdas no lugar do ESM.
  - **Passo 4:** o comando `list-event-source-mappings` é trocado por `docker compose logs poller --tail 20`.
  - **Passo 5:** entra o comando `docker compose up -d --build --wait poller`, para atualizar o *poller*. A frase sobre reprocessar ao recriar o LocalStack é trocada por: o *poller* continua do último offset confirmado; `docker compose down` apaga tópicos e offsets e recomeça do zero.

### 4.13 Poller

#### 4.13.1 Mapeamentos

| Tópico (variável) | Função (variável) | Grupo de consumidores (variável) |
| --- | --- | --- |
| `TOPICO_PROPOSTAS_RECEBIDAS` | `FUNCAO_PROCESSADOR_PROPOSTA` | `POLLER_GRUPO_PROCESSADOR_PROPOSTA` |
| `TOPICO_PROPOSTAS_AVALIADAS` | `FUNCAO_DESPACHANTE_NOTIFICACAO` | `POLLER_GRUPO_DESPACHANTE_NOTIFICACAO` |

Os dois mapeamentos ficam definidos **em um único lugar** do código, montados a partir da configuração.

#### 4.13.2 Classes

Todas as classes são `sealed`, e as dependências são passadas pelo construtor. A composição é manual, no `Program.cs`, sem container de injeção.

| Classe | Responsabilidade |
| --- | --- |
| `ConfiguracaoPoller` (`record`) | Lê, uma vez, todas as variáveis do *poller* por um método estático `Ler(Func<string, string?> lerVariavel)`, para que os testes não dependam do ambiente real. Variável ausente ou vazia gera exceção com o nome da variável. Números (`POLLER_TAMANHO_LOTE`, `POLLER_JANELA_LOTE_MS`, `POLLER_ESPERA_NOVA_TENTATIVA_MS`) precisam ser inteiros maiores que zero; senão, a exceção cita a variável. |
| `Mapeamento` (`record`) | Tópico, função e grupo de consumidores. |
| `MensagemConsumida` (`record`) | Tópico, partição, offset, data e hora (`DateTimeOffset`, UTC), chave (`byte[]?`) e valor (`byte[]?`). Separa a montagem do evento do tipo do Confluent. |
| `MontadorKafkaEvent` (estática, sem I/O) | `Montar(IReadOnlyList<MensagemConsumida>, string bootstrapServers)` devolve um `KafkaEvent`. `Serializar(KafkaEvent)` devolve o JSON com o `DefaultLambdaJsonSerializer`, o mesmo que as Lambdas usam para ler. |
| `IInvocadorLambda` / `InvocadorLambda` | `InvocarAsync(string funcao, string payload, CancellationToken)` devolve `ResultadoInvocacao`. A implementação recebe um `IAmazonLambda`, invoca com `RequestResponse` e devolve falha se houver `FunctionError` ou status diferente de `200`. Exceções do SDK são capturadas e viram falha com o tipo da exceção. |
| `ResultadoInvocacao` (`record`) | `Sucesso` e `Motivo` (texto curto, sem payload). |
| `ConsumidorTopico` | Recebe um `IConsumer<byte[]?, byte[]?>`, o `IInvocadorLambda`, o `IRegistroPoller`, o `Mapeamento` e a configuração. `ProcessarProximoLoteAsync(CancellationToken)` faz uma rodada da seção 4.13.4 e devolve se entregou um lote. `ExecutarAsync(CancellationToken)` repete as rodadas até o cancelamento. |
| `IRegistroPoller` / `RegistroPollerConsole` | Escreve uma linha por evento de log na saída padrão, no formato `poller: <mensagem>`. É a única classe do *poller* que usa `Console`. |

O `Program.cs`:

1. lê a configuração, e qualquer erro termina o processo com código diferente de zero;
2. cria **um** `AmazonLambdaClient` com `ServiceURL` igual a `POLLER_LAMBDA_ENDPOINT` e timeout de 90 segundos, maior que o maior timeout das Lambdas (60 s);
3. cria um consumidor Kafka por mapeamento, com as opções da seção 4.13.5;
4. roda os dois `ConsumidorTopico` em paralelo;
5. ao receber `SIGTERM` ou `Ctrl+C`, cancela, fecha os consumidores (`Close`) e termina com código `0`.

#### 4.13.3 Formato do `KafkaEvent`

| Campo | Valor |
| --- | --- |
| `EventSource` | `SelfManagedKafka` |
| `BootstrapServers` | `KAFKA_BOOTSTRAP_SERVERS` |
| `Records` | Dicionário com chave `<topico>-<particao>` e, como valor, a lista dos registros daquela partição, na ordem dos offsets |
| `Topic`, `Partition`, `Offset` | Os da mensagem |
| `Timestamp` | Data e hora da mensagem, em milissegundos desde 1970 (UTC) |
| `TimestampType` | `CREATE_TIME` |
| `Key` | Chave em Base64, como no ESM da AWS; `null` se a mensagem não tiver chave |
| `Value` | `MemoryStream` com os bytes do valor; o serializador escreve em Base64 |
| `Headers` | Lista vazia |

#### 4.13.4 Uma rodada de consumo

1. Chama `Consume` com timeout de `POLLER_JANELA_LOTE_MS`. Se nada chegar, termina a rodada sem invocar.
2. Continua chamando `Consume` até juntar `POLLER_TAMANHO_LOTE` mensagens ou até acabar a janela, contada a partir da primeira mensagem.
3. Monta e serializa o `KafkaEvent` e invoca a função do mapeamento.
4. **Sucesso:**
   1. faz `Commit` com, para cada partição, o último offset do lote mais um;
   2. registra `lote entregue (topico=<t>, particao=<p>, offsets=<inicio>-<fim>, mensagens=<n>, funcao=<f>)`, uma linha por partição.
5. **Falha:**
   1. não faz `Commit`;
   2. faz `Seek` de cada partição para o primeiro offset dela no lote;
   3. registra `falha ao entregar lote (topico=<t>, particao=<p>, offsets=<inicio>-<fim>, funcao=<f>, motivo=<motivo>)`;
   4. espera `POLLER_ESPERA_NOVA_TENTATIVA_MS`.

   A próxima rodada lê o mesmo lote de novo.

Os logs nunca incluem chave, valor nem payload (RN-17).

#### 4.13.5 Consumidor Kafka

| Opção | Valor | Por quê |
| --- | --- | --- |
| `BootstrapServers` | `KAFKA_BOOTSTRAP_SERVERS` | — |
| `GroupId` | do mapeamento | Um grupo por função, como um ESM por função |
| `AutoOffsetReset` | `Earliest` | Equivale ao `TRIM_HORIZON`: um grupo novo lê desde o início |
| `EnableAutoCommit` | `false` | O commit só acontece depois do sucesso (RN-15) |
| `EnableAutoOffsetStore` | `false` | Idem |

#### 4.13.6 Container

- **`Dockerfile`**, com contexto de build na raiz do repositório:
  - etapa de build com `mcr.microsoft.com/dotnet/sdk:10.0`; copia `global.json`, `Directory.Build.props`, `Directory.Packages.props` e `src/MotorCredito.Poller/`, e roda `dotnet publish -c Release`;
  - etapa final com `mcr.microsoft.com/dotnet/runtime:10.0`, rodando `dotnet MotorCredito.Poller.dll` com um usuário que não seja `root`.
- **Serviço `poller` no compose:**
  - `build` com `context: .` e `dockerfile: src/MotorCredito.Poller/Dockerfile`;
  - `depends_on` no `localstack` com `condition: service_healthy`;
  - sem portas e sem `restart`: se o processo terminar por erro de configuração, o `--wait` falha à vista;
  - variáveis: `KAFKA_BOOTSTRAP_SERVERS`, `TOPICO_PROPOSTAS_RECEBIDAS`, `TOPICO_PROPOSTAS_AVALIADAS`, `FUNCAO_PROCESSADOR_PROPOSTA`, `FUNCAO_DESPACHANTE_NOTIFICACAO`, `AWS_DEFAULT_REGION`, `AWS_ACCESS_KEY_ID`, `AWS_SECRET_ACCESS_KEY` e todas as `POLLER_*`. O *poller* não recebe `LOCALSTACK_AUTH_TOKEN`.

### 4.14 Alterações na spec 00

Estas alterações valem pela spec 00, EC-03 e EC-06:

- **Mapa do repositório (seção 3):** entra a linha `src/MotorCredito.Poller/` com `Poller que faz o papel do ESM no ambiente local (ADR 0005)`.
- **Regras de referência (seção 3):** entra a linha `MotorCredito.Poller → nenhum projeto`, e a frase final passa a ser: "Uma Lambda **nunca** referencia outra Lambda nem o *poller*."
- **Bibliotecas permitidas (seção 4.2):**
  - `Kafka (producer)` passa a ser `Kafka (producer nas Lambdas, consumer no poller)`;
  - `Invocação entre Lambdas` passa a ser `Invocação entre Lambdas e pelo poller`.

### 4.15 Alteração em `.github/instructions/csharp-lambda.instructions.md`

Entra uma seção nova, depois de "Handlers das Lambdas":

```markdown
## Projeto `MotorCredito.Poller`

- Não é uma Lambda: as regras de handler acima não se aplicam a ele.
- Faz o papel do ESM no ambiente local (ADR 0005) e não contém regra de negócio.
- Clientes (`IConsumer`, `AmazonLambdaClient`) são criados uma vez, no `Program.cs`.
- Variáveis de ambiente são lidas uma vez, por `ConfiguracaoPoller`.
- `RegistroPollerConsole` é a única classe que usa `Console`. Nunca registre chave, valor ou payload de mensagem.
```

---

## 5. Testes *(revisado)*

### 5.1 Testes automatizados

**Lambdas** (`MotorCredito.Lambda.ProcessadorProposta.Tests` e `MotorCredito.Lambda.DespachanteNotificacao.Tests`), sem mudança na revisão 2:

| Teste | Tipo | Cobre |
| --- | --- | --- |
| `Deve_retornar_quantidade_de_registros_Quando_lote_tem_registros` | unitário | RN-08 |
| `Deve_retornar_zero_registros_Quando_lote_nao_tem_registros` | unitário | RN-08, EC-09 |
| `Deve_registrar_topico_particao_e_offset_Quando_registro_e_recebido` | unitário | RN-08 |
| `Deve_nao_registrar_chave_nem_valor_Quando_registro_e_recebido` | unitário | RN-08, RN-03 |
| `Deve_contar_registro_sem_excecao_Quando_valor_nao_e_json` | unitário | EC-08 |

**Poller** (`MotorCredito.Poller.Tests`):

| Teste | Classe testada | Tipo | Cobre |
| --- | --- | --- | --- |
| `Deve_ler_configuracao_Quando_todas_as_variaveis_existem` | `ConfiguracaoPoller` | unitário | RN-02 |
| `Deve_lancar_excecao_com_nome_da_variavel_Quando_variavel_falta` | `ConfiguracaoPoller` | unitário | RN-02, EC-20 |
| `Deve_lancar_excecao_com_nome_da_variavel_Quando_numero_e_invalido` | `ConfiguracaoPoller` | unitário | RN-02, EC-20 |
| `Deve_agrupar_registros_por_topico_e_particao_Quando_lote_tem_varias_particoes` | `MontadorKafkaEvent` | unitário | RN-14 |
| `Deve_preencher_campos_do_evento_Quando_evento_e_montado` | `MontadorKafkaEvent` | unitário | RN-14 |
| `Deve_codificar_chave_e_valor_em_base64_Quando_evento_e_serializado` | `MontadorKafkaEvent` | unitário | RN-14 |
| `Deve_ser_lido_pelo_serializador_da_Lambda_Quando_evento_e_serializado` | `MontadorKafkaEvent` | unitário | RN-14, CA-07 |
| `Deve_aceitar_chave_nula_Quando_mensagem_nao_tem_chave` | `MontadorKafkaEvent` | unitário | EC-18 |
| `Deve_retornar_sucesso_Quando_lambda_responde_sem_erro` | `InvocadorLambda` | unitário | RN-15 |
| `Deve_retornar_falha_Quando_resposta_tem_FunctionError` | `InvocadorLambda` | unitário | RN-15, EC-17 |
| `Deve_retornar_falha_sem_lancar_Quando_sdk_lanca_excecao` | `InvocadorLambda` | unitário | RN-15, EC-16 |
| `Deve_nao_invocar_Quando_nenhuma_mensagem_chega_na_janela` | `ConsumidorTopico` | unitário | RN-14 |
| `Deve_respeitar_tamanho_maximo_Quando_ha_mais_mensagens_que_o_lote` | `ConsumidorTopico` | unitário | RN-14 |
| `Deve_confirmar_ultimo_offset_mais_um_Quando_invocacao_tem_sucesso` | `ConsumidorTopico` | unitário | RN-15, CA-15 |
| `Deve_nao_confirmar_e_voltar_offsets_Quando_invocacao_falha` | `ConsumidorTopico` | unitário | RN-15, CA-16, EC-16 |
| `Deve_nao_registrar_chave_nem_valor_Quando_lote_e_processado` | `ConsumidorTopico` | unitário | RN-17 |

Regras para esses testes:

- O `IConsumer<byte[]?, byte[]?>`, o `IAmazonLambda`, o `IInvocadorLambda` e o `IRegistroPoller` são mocks do NSubstitute. Nenhum teste acessa o Kafka nem o LocalStack.
- Os testes de `ConsumidorTopico` usam `POLLER_ESPERA_NOVA_TENTATIVA_MS` igual a `1` e uma janela curta, para não depender de `Thread.Sleep`.
- O teste `Deve_ser_lido_pelo_serializador_da_Lambda...` serializa com o `MontadorKafkaEvent` e lê de volta com o `DefaultLambdaJsonSerializer`. O resultado precisa ter os mesmos tópico, partição, offset e bytes do valor.
- No teste de chave e valor, a chave é `PROP-2026-001` e o valor tem o CPF `12345678901`. Nenhuma linha registrada pode conter os dois.

**Arquitetura** (`MotorCredito.Arquitetura.Tests`):

| Teste | Tipo | Cobre |
| --- | --- | --- |
| `Deve_conter_todos_os_projetos_de_src_e_tests_Quando_solution_e_lida` (alterado: 14 projetos, 7 + 7) | arquitetura | RN-16, CA-01, CA-17 |
| `Deve_nao_referenciar_nenhum_projeto_Quando_projeto_e_Poller` | arquitetura | RN-16, CA-17 |
| `Deve_nao_referenciar_Poller_Quando_projeto_e_Lambda` (`[Theory]`, um caso por Lambda) | arquitetura | RN-16, CA-17 |

Os outros testes de arquitetura e os do domínio continuam passando sem alteração.

### 5.2 Verificações manuais

A pessoa que implementa roda as VMs **na ordem**, na raiz do repositório, com o `.env` atualizado a partir do `.env.example` e o token preenchido.

| ID | Comando | Resultado esperado | Cobre |
| --- | --- | --- | --- |
| VM-01 | `for f in infra/kafka/*.sh infra/localstack/init/ready.d/*.sh scripts/*.sh; do bash -n "$f" \|\| echo "erro: $f"; done` | Nenhuma saída | RN-12 |
| VM-02 | `ls -l infra/kafka/*.sh infra/localstack/init/ready.d/*.sh scripts/*.sh` e `git check-attr eol -- scripts/aws-local.sh` | Todos com `x` na permissão; `eol: lf` | RN-12, EC-14 |
| VM-03 | `for v in $(grep -oE '\$\{[A-Z0-9_]+' docker-compose.yml \| tr -d '${' \| sort -u); do grep -q "^$v=" .env.example \|\| echo "faltando: $v"; done` | Nenhuma saída | RN-02, CA-12 |
| VM-04 | `grep '^LOCALSTACK_AUTH_TOKEN=' .env.example` | `LOCALSTACK_AUTH_TOKEN=`, sem valor | RN-03, CA-12 |
| VM-05 | `LOCALSTACK_AUTH_TOKEN= docker compose up -d; echo $?` | Erro citando `LOCALSTACK_AUTH_TOKEN`, código diferente de `0` e nenhum container criado | RN-03, CA-09, EC-03 |
| VM-06 | `TOPICO_PROPOSTAS_RECEBIDAS= docker compose up -d; echo $?` | Erro citando `TOPICO_PROPOSTAS_RECEBIDAS` e código diferente de `0` | RN-02, EC-04 |
| VM-07 *(revisado)* | `./scripts/empacotar-lambdas.sh && docker compose up -d --build --wait; echo $?`, e depois `docker compose ps -a --format "{{.Service}} {{.State}} {{.Ports}}"` | Código `0`. `kafka`, `mongodb`, `akhq`, `localstack` e `poller` com estado `running`; `kafka-init` com estado `exited` (código `0`). Toda porta publicada começa com `127.0.0.1`; o `kafka` e o `poller` não publicam porta. | RN-01, RN-13, CA-02, EC-05 |
| VM-08 | `docker compose exec kafka /opt/kafka/bin/kafka-topics.sh --bootstrap-server kafka:9092 --describe` | Os dois tópicos, com `PartitionCount: 3` e `ReplicationFactor: 1` | RN-04, CA-03 |
| VM-09 | `docker compose exec kafka /opt/kafka/bin/kafka-configs.sh --bootstrap-server kafka:9092 --entity-type brokers --entity-name 1 --describe --all \| grep auto.create.topics.enable` | `auto.create.topics.enable=false` | RN-04, CA-03 |
| VM-10 | `./scripts/aws-local.sh lambda list-functions --query "Functions[].[FunctionName,Runtime,Architectures[0],Handler,Timeout,MemorySize]" --output table` | 4 linhas com os valores da tabela 4.6.2 | RN-05, RN-09, CA-04 |
| VM-11 | `./scripts/aws-local.sh lambda get-function-configuration --function-name <nome> --query Environment.Variables`, para cada uma das 4 funções | Exatamente as variáveis da tabela 4.6.3 | RN-03, RN-05, CA-04 |
| VM-12 | `./scripts/aws-local.sh lambda invoke --function-name motor-regras-score --cli-binary-format raw-in-base64-out --payload '"ping"' /tmp/motor.json && cat /tmp/motor.json` | `"motor-regras-score: esqueleto"` | RN-06, CA-05 |
| ~~VM-13~~ | ~~`list-event-source-mappings`~~ | Removida na revisão 2: não há ESM. Substituída pela VM-26. | — |
| VM-14 *(revisado)* | `./scripts/publicar-evento-teste.sh --id PROP-VM-14`; esperar 30 s; `docker compose logs poller --since 2m`; `./scripts/aws-local.sh logs tail /aws/lambda/processador-proposta --since 10m` | No `poller`: `lote entregue (topico=credito.propostas.recebidas, ..., funcao=processador-proposta)`. No processador: `registro recebido` e `lote com 1 registro(s)`. Nenhuma linha contém `12345678901`. | RN-06, RN-08, RN-11, RN-14, RN-17, CA-07 |
| VM-15 *(revisado)* | `./scripts/publicar-evento-teste.sh --avaliada --id PROP-VM-15`; esperar 30 s; `docker compose logs poller --since 2m`; `./scripts/aws-local.sh logs tail /aws/lambda/despachante-notificacao --since 10m` | O mesmo da VM-14, com o tópico de avaliadas e o despachante | RN-06, RN-08, RN-11, RN-14, CA-07 |
| VM-16 | `./scripts/aws-local.sh lambda get-function-url-config --function-name consulta-proposta --query "[FunctionUrl,AuthType]"` | Uma URL `http://...lambda-url...localstack.cloud:4566/` e `NONE` | RN-06, CA-08 |
| VM-17 | `t="$(sed -n 's/^LOCALSTACK_AUTH_TOKEN=//p' .env)"; docker compose logs 2>&1 \| grep -cF "$t"; unset t` | `0` | RN-03, CA-09 |
| VM-18 | `./scripts/publicar-evento-teste.sh --id 'PROP 1\|x'; echo $?` | Mensagem de `idProposta` inválido e código diferente de `0` | RN-11, CA-10, EC-10 |
| VM-19 | `printf 'a\nb\n' > /tmp/duas.txt; ./scripts/publicar-evento-teste.sh --arquivo /tmp/duas.txt; echo $?`, e depois `printf 'nao-e-json\n' > /tmp/ruim.txt; ./scripts/publicar-evento-teste.sh --id PROP-VM-19 --arquivo /tmp/ruim.txt`; esperar 30 s e ver os logs do `poller` e do processador | O primeiro termina com erro e código diferente de `0`. O segundo publica; o *poller* entrega o lote uma vez, e o processador mostra `lote com 1 registro(s)` uma única vez para esse offset. | CA-10, EC-08, EC-11 |
| VM-20 | `AWS_PROFILE=nao-existe AWS_SESSION_TOKEN=falso ./scripts/aws-local.sh lambda list-functions --query "length(Functions)"` | `4` | RN-10, CA-11, EC-13 |
| ~~VM-21~~ | ~~Recriar o LocalStack e ver o reprocessamento~~ | Removida na revisão 2: com o *poller*, recriar o LocalStack não reprocessa. Substituída pela VM-28. | — |
| VM-22 | `mv dist dist.bak && docker compose up -d --force-recreate --wait localstack; echo $?`; `docker compose logs localstack \| grep empacotar-lambdas`; depois `mv dist.bak dist && docker compose up -d --force-recreate --wait localstack` | Código diferente de `0` e a mensagem da seção 4.6.4, passo 3. Depois de restaurar a pasta, a subida volta a passar. | RN-05, EC-12 |
| VM-23 | `docker compose stop kafka && ./scripts/publicar-evento-teste.sh; echo $?`; depois `docker compose down` | Mensagem `Kafka não está rodando...` e código diferente de `0` | RN-11, CA-10, EC-15 |
| VM-24 | Ler as seções 3, 4, 6, 7, 8, 9 e 11 do README | Mudanças da seção 4.12 aplicadas; nenhuma seção renumerada | CA-14 |
| VM-25 | Ler a ADR 0005, a linha de status da ADR 0003, as pendências do `memory.md`, as alterações da spec 00 e as instruções do Copilot | Conforme as seções 4.11, 4.14 e 4.15 | RN-09, CA-13 |
| VM-26 | Logo depois da VM-12: `docker compose logs poller` | Uma linha de início para cada mapeamento da tabela 4.13.1, sem erro | RN-14, CA-15 |
| VM-27 | Depois da VM-15: `docker compose exec kafka /opt/kafka/bin/kafka-consumer-groups.sh --bootstrap-server kafka:9092 --describe --all-groups` | Os dois grupos da tabela 4.13.1, com `LAG` `0` em todas as partições | RN-15, CA-15 |
| VM-28 | Depois da VM-20: `docker compose stop localstack`; `./scripts/publicar-evento-teste.sh --id PROP-VM-28`; esperar 20 s; `docker compose logs poller --since 1m`; depois `docker compose up -d --force-recreate --wait localstack`; esperar 30 s; `docker compose logs poller --since 1m` e `./scripts/aws-local.sh logs tail /aws/lambda/processador-proposta --since 5m` | Primeiro: linhas `falha ao entregar lote` repetidas, para o mesmo offset. Depois de o LocalStack voltar: `lote entregue` desse offset, e o processador recebe **só** essa mensagem, sem repetir as das VMs anteriores. | RN-15, CA-16, EC-07, EC-16 |
| VM-29 | `docker compose restart poller`; esperar 10 s; `docker compose logs poller --since 30s` | Linhas de início, sem `lote entregue` de mensagens já confirmadas | RN-15, EC-19 |
| VM-31 | Depois da VM-29: docker compose stop poller; ./scripts/publicar-evento-teste.sh --id PROP-VM-31; docker compose exec kafka /opt/kafka/bin/kafka-consumer-groups.sh --bootstrap-server kafka:9092 --delete --group poller-processador-proposta; docker compose start poller; esperar 30 s; docker compose logs poller --since 1m | O grupo é apagado sem erro. Ao voltar, o poller cria o grupo de novo e entrega lotes do tópico de recebidas começando no offset 0 de cada partição, incluindo a mensagem publicada com ele parado. | EC-06 |
| VM-30 | `cat .dockerignore` | Contém `.env`, `.git`, `dist/`, `**/bin/` e `**/obj/` | RN-03 |

---

## 6. Critérios de Aceitação (CA)

- **CA-01** *(revisado)* — `dotnet build` termina sem erros e sem warnings, `dotnet test` passa, e a solution tem 14 projetos.
- **CA-02** *(revisado)* — `docker compose up -d --build --wait` termina com código `0`, com todos os serviços no estado da VM-07.
- **CA-03** — Os dois tópicos existem com o número de partições do `.env`, e a criação automática de tópicos está desligada.
- **CA-04** — As quatro Lambdas existem com runtime `dotnet10`, a arquitetura do `.env`, os handlers da spec 01, os parâmetros da tabela 4.6.2 e as variáveis da tabela 4.6.3.
- **CA-05** — A invocação direta do `motor-regras-score` devolve o texto do esqueleto.
- ~~**CA-06** — Os dois ESMs existem, com estado `Enabled` e posição inicial `TRIM_HORIZON`.~~ Removido na revisão 2: não há ESM (ADR 0005).
- **CA-07** *(revisado)* — Uma mensagem publicada no tópico de recebidas chega ao `processador-proposta`, e uma no tópico de avaliadas chega ao `despachante-notificacao`, as duas pelo *poller*, num `KafkaEvent` que o serializador da Lambda lê. Os logs mostram tópico, partição e offset, e nunca a chave nem o valor.
- **CA-08** — O `consulta-proposta` tem Function URL com `AuthType` `NONE`.
- **CA-09** — Sem token, o compose não sobe. Com token, o valor dele não aparece em nenhum log.
- **CA-10** — O `publicar-evento-teste.sh` publica eventos válidos e recusa `idProposta` inválido, arquivo inválido e Kafka parado.
- **CA-11** — O `aws-local.sh` funciona e ignora credenciais AWS reais da sessão.
- **CA-12** — O `.env.example` documenta todas as variáveis usadas pelo compose, pelos scripts e pelo *poller*, com o token vazio.
- **CA-13** *(revisado)* — A ADR 0005 existe; a ADR 0003 teve só o status alterado; a spec 00, as instruções do Copilot e o `memory.md` refletem as seções 4.11, 4.14 e 4.15.
- **CA-14** *(revisado)* — As seções 3, 4, 6, 7, 8, 9 e 11 do README refletem a seção 4.12.
- **CA-15** — O *poller* lê os dois tópicos com grupos próprios e só confirma o offset depois de a Lambda responder com sucesso; depois das entregas, o `LAG` é zero.
- **CA-16** — Se a Lambda estiver indisponível ou falhar, o *poller* não confirma o lote, tenta de novo o mesmo lote e o entrega quando a Lambda volta, sem perder nem pular mensagens.
- **CA-17** — O `MotorCredito.Poller` não referencia nenhum projeto, e nenhum projeto referencia o `MotorCredito.Poller`, conforme os testes de arquitetura.

---

## 7. Non-Goals *(revisado)*

- **ESM no LocalStack.** O ESM não é criado; o *poller* faz esse papel (ADR 0005).
- **Recursos do ESM real que o *poller* não emula:**
  - escala automática de *pollers*;
  - destino de falha (*on-failure destination*);
  - filtros de evento;
  - `Headers` preenchidos;
  - autenticação SASL ou TLS.
- **Lógica das Lambdas.** As Lambdas não decodificam o `KafkaEvent`, não validam o payload, não acessam o MongoDB, não publicam no Kafka e não chamam o motor: specs 06 a 09.
- **Mensagem que sempre falha.** Ela trava a partição, como no ESM sem destino de falha (EC-17). Evitar isso é responsabilidade das Lambdas, que não devem lançar exceção para mensagem inválida (specs 07 e 08).
- **Resposta HTTP da Function URL:** spec 09.
- **Índices e coleções do MongoDB:** spec 04.
- **Formato definitivo dos logs:** spec 05. O *poller* segue a seção 4.13.2.
- **Persistência entre subidas:** não há volumes, nem persistência do LocalStack.
- **Acesso ao Kafka pela máquina:** o Kafka não é exposto; o acesso é pelo AKHQ e pelo script.
- **Autenticação no MongoDB e no Kafka.**
- **Reexecução do script de `ready.d` no mesmo LocalStack.**
- **Licença do LocalStack.** Esta spec não decide se o uso se enquadra no plano Hobby; isso continua como pendência no `memory.md`.
- **Edição das specs 01 e 02.**

---

## 8. Edge Cases *(revisado)*

- ~~**EC-01 — O LocalStack recusa o ESM por falta de autenticação (variante A).**~~ Encerrado na revisão 2: aconteceu e levou à variante B, que também falhou.
- ~~**EC-02 — O ESM não funciona nas duas variantes.**~~ Encerrado na revisão 2: aconteceu, e a spec foi corrigida para o plano B (ADR 0005).
- **EC-03 — `LOCALSTACK_AUTH_TOKEN` vazio ou ausente.** O compose recusa a subida, com uma mensagem que cita a variável, antes de criar qualquer container.
- **EC-04 — `.env` desatualizado, com alguma variável faltando.** O compose recusa a subida, com uma mensagem que cita a variável e manda comparar com o `.env.example`.
- **EC-05 — Primeira subida lenta.** O download das imagens, o build do *poller* e a emulação `x86_64` podem levar minutos. O healthcheck do LocalStack e os timeouts toleram isso.
- **EC-06 — Mensagem publicada antes de o *poller* subir** *(revisado)*. Com `AutoOffsetReset` `Earliest`, um grupo novo lê desde o início, e a mensagem é entregue quando o *poller* começa.
- **EC-07 — LocalStack recriado com mensagens nos tópicos** *(revisado)*. Os offsets confirmados ficam no Kafka, então nada é reprocessado. O que estava pendente é entregue quando as Lambdas voltam. Para recomeçar do zero, use `docker compose down`.
- **EC-08 — Mensagem que não é JSON.** O esqueleto conta o registro sem lançar exceção, então o *poller* confirma e não tenta de novo.
- **EC-09 — Lote com `Records` nulo ou vazio.** O esqueleto devolve `lote com 0 registro(s)`, sem exceção.
- **EC-10 — `--id` fora da regra da spec 02.** O script recusa antes de publicar.
- **EC-11 — `--arquivo` inexistente, vazio ou com mais de uma linha.** O script recusa antes de publicar.
- **EC-12 — Pasta `dist/` ou algum ZIP ausente.** O script de `ready.d` falha com a mensagem da seção 4.6.4, o healthcheck do LocalStack não passa e o `docker compose up -d --build --wait` termina com código diferente de zero.
- **EC-13 — Credenciais AWS reais na sessão do terminal.** O `aws-local.sh` ignora essas credenciais e usa só as do `.env`.
- **EC-14 — Script salvo com fim de linha CRLF.** O `.gitattributes` força LF nos `.sh`.
- **EC-15 — Kafka parado ao publicar.** O script avisa que o ambiente não está de pé e termina com código diferente de zero.
- **EC-16 — Lambda indisponível** (LocalStack parado ou recriando, função ainda não ativa, erro de rede). O *poller* registra a falha, não confirma, volta os offsets e tenta de novo a cada `POLLER_ESPERA_NOVA_TENTATIVA_MS`, sem perder mensagens.
- **EC-17 — Lambda responde com `FunctionError`.** O *poller* trata como falha (ADR 0001, item 3) e tenta o mesmo lote de novo. Se a falha for permanente, a partição fica travada, como no ESM sem destino de falha (Non-Goals).
- **EC-18 — Mensagem sem chave.** O registro vai com `Key` igual a `null`, sem erro.
- **EC-19 — *Poller* reiniciado.** Ele continua do último offset confirmado de cada grupo, sem reentregar o que já foi confirmado.
- **EC-20 — Variável do *poller* ausente ou inválida.** O compose recusa a subida, se a variável faltar no `.env`. Se o valor for inválido (por exemplo, `POLLER_TAMANHO_LOTE=0`), o *poller* termina com uma mensagem que cita a variável, e o `--wait` falha.