# Spec 03 — Ambiente Docker e LocalStack

- **Status:** Aprovada
- **Objetivo:** subir Kafka, MongoDB, AKHQ e LocalStack com um único `docker compose up` e criar no LocalStack as quatro Lambdas, os dois Event Source Mappings (ESM) e a Function URL. Esta spec também faz a prova pedida pela ADR 0003: mostrar que uma Lambda .NET é acionada via ESM por uma mensagem do Kafka no plano Hobby. Por fim, cria os scripts de apoio para publicar eventos de teste e para usar o AWS CLI contra o LocalStack.
- **Depende de:** [Spec 00](./00_especificacao-constituicao-e-convencoes.md), [Spec 01](./01_especificacao-estrutura-da-solution-e-empacotamento-dotnet.md), [Spec 02](./02_especificacao-contratos-de-eventos-e-modelo-de-dados.md), [ADR 0001](../../docs/adr/0001-invocacao-sincrona-entre-lambdas.md), [ADR 0002](../../docs/adr/0002-runtime-dotnet10-gerenciado-vs-native-aot.md), [ADR 0003](../../docs/adr/0003-emulador-local-localstack.md)

---

## 1. Regras de Negócio (RN)

- **RN-01 — Um comando sobe tudo.** `docker compose up -d --wait` sobe todos os serviços da seção 4.1. O comando só termina com sucesso quando os tópicos e todos os recursos do LocalStack já existem. Se qualquer etapa falhar, ele termina com código de saída diferente de zero.
- **RN-02 — Configuração só pelo `.env`.** O `docker-compose.yml` e os scripts leem do `.env` todos os endpoints, credenciais e nomes de tópicos, coleções, banco e funções. O `.env.example` documenta cada variável com um comentário. Nenhum desses valores fica fixo no compose ou nos scripts (spec 00, RN-07). Os itens abaixo são da infraestrutura, não da aplicação, e por isso podem ficar fixos no compose ou no script de inicialização:
  - tags das imagens;
  - portas;
  - nome do projeto e da rede;
  - os parâmetros da tabela 4.6.2.
- **RN-03 — Token do LocalStack protegido.**
  - O valor de `LOCALSTACK_AUTH_TOKEN` fica só no `.env`. No `.env.example`, a variável existe com valor vazio.
  - O compose não sobe se o token estiver vazio ou ausente.
  - Nenhum script imprime o token, registra o token em log ou repassa o token para as Lambdas.
  - Nenhuma verificação desta spec usa comandos que mostram variáveis de ambiente resolvidas, como `docker compose config`, `docker inspect`, `env` ou `printenv`.
- **RN-04 — Tópicos criados de forma explícita.** O serviço `kafka-init` cria os dois tópicos, com o número de partições de `KAFKA_PARTICOES_POR_TOPICO` e fator de replicação 1. O broker não cria tópicos automaticamente, para que um nome de tópico errado gere erro em vez de criar um tópico novo.
- **RN-05 — Lambdas criadas a partir de `dist/`.** O script de inicialização do LocalStack cria as quatro Lambdas a partir dos ZIPs gerados pela spec 01. Cada Lambda é criada com:
  - runtime `dotnet10`;
  - a arquitetura definida em `LAMBDA_ARCHITECTURE`;
  - o handler da tabela 4.4 da spec 01;
  - os parâmetros e as variáveis de ambiente da seção 4.6.

  Se algum ZIP estiver faltando, o script para e mostra uma mensagem pedindo para rodar o empacotamento.
- **RN-06 — Gatilhos.**
  - O `processador-proposta` tem um ESM no tópico de propostas recebidas.
  - O `despachante-notificacao` tem um ESM no tópico de propostas avaliadas.
  - Os dois ESMs são do tipo Kafka *self-managed*, usam o broker de `KAFKA_BOOTSTRAP_SERVERS` e começam pela posição `TRIM_HORIZON`.
  - O `consulta-proposta` tem uma Function URL com `AuthType` `NONE`; a autenticação está fora do escopo (seção 13 do README).
  - O `motor-regras-score` não tem gatilho: ele só é chamado por invocação direta (ADR 0001).
- **RN-07 — Prova do ESM antes de fechar a spec.** Esta spec só passa para `Implementada` depois que as verificações manuais do ESM (VM-14 e VM-15) passarem na máquina de quem implementa (ADR 0003, item 3). A seção 2.2 define a ordem de trabalho.
- **RN-08 — Esqueleto das Lambdas acionadas por ESM.** Para a prova funcionar, o `processador-proposta` e o `despachante-notificacao` passam a receber um `KafkaEvent`. Para cada registro do lote, a Lambda registra em log só o tópico, a partição e o offset, e devolve a quantidade de registros.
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
- **RN-13 — Portas só no localhost.** As portas publicadas (`4566`, `8080` e `27017`) ficam presas a `127.0.0.1`. O Kafka não publica porta para a máquina. O MongoDB roda sem autenticação e, por isso, não fica acessível fora da máquina.

---

## 2. Comportamento Esperado

### 2.1 Para quem usa o projeto

1. Copia o `.env.example` para `.env` e preenche o `LOCALSTACK_AUTH_TOKEN`.
2. Roda `./scripts/empacotar-lambdas.sh`, que gera os quatro ZIPs em `dist/` (spec 01).
3. Roda `docker compose up -d --wait`, que executa, nesta ordem:
   1. o `kafka` sobe e fica saudável;
   2. o `kafka-init` cria os dois tópicos e termina com código `0`;
   3. o `mongodb` sobe e fica saudável;
   4. o `akhq` sobe em `http://localhost:8080`;
   5. o `localstack` sobe e roda o script de `ready.d`, que:
      1. cria a role;
      2. cria as quatro Lambdas e espera todas ficarem ativas;
      3. cria os dois ESMs e espera os dois ficarem `Enabled`;
      4. cria a Function URL;
      5. mostra um resumo.

      O `localstack` só fica saudável depois que esse script termina com sucesso.
4. Roda `./scripts/aws-local.sh lambda list-functions` e vê as quatro Lambdas.
5. Roda `./scripts/publicar-evento-teste.sh`. Em poucos segundos, o log do `processador-proposta` mostra o lote recebido.
6. Depois de mudar o código, empacota de novo e roda `docker compose up -d --force-recreate --wait localstack`.
7. Para desligar, roda `docker compose down`. Como não há volumes, nada é guardado: a próxima subida começa vazia.

### 2.2 Ordem de trabalho para quem implementa

1. Implementar os arquivos da seção 3, **exceto** a ADR 0005 e a mudança de status da ADR 0003.
2. Rodar `dotnet build` e `dotnet test` (etapa 5 do prompt `implementar-especificacao`).
3. **Parar** e pedir para a pessoa rodar as verificações manuais da seção 5.2, na ordem. Quem roda as VMs é a pessoa, porque elas usam o `.env` com o token real.
4. Se a VM-13 mostrar que o LocalStack recusou o ESM porque falta autenticação, trocar para a variante B da seção 4.7 e repetir da VM-13 à VM-15 (EC-01).
5. Se a prova falhar nas duas variantes, parar (EC-02).
6. Com todas as VMs passando:
   1. escrever a ADR 0005;
   2. alterar o status da ADR 0003;
   3. só então fechar a spec (etapa 6 do prompt).

---

## 3. Arquivos e Onde Alterar

| Arquivo | Ação | O que muda |
| --- | --- | --- |
| `docker-compose.yml` | criar | Serviços `kafka`, `kafka-init`, `mongodb`, `akhq` e `localstack` (seção 4.1) |
| `.env.example` | alterar | Todas as variáveis da seção 4.3 |
| `.gitattributes` | criar | `*.sh text eol=lf` |
| `infra/kafka/criar-topicos.sh` | criar | Cria os dois tópicos (seção 4.5) |
| `infra/localstack/init/ready.d/01-criar-recursos.sh` | criar | Cria a role, as Lambdas, os ESMs e a Function URL (seção 4.6) |
| `scripts/aws-local.sh` | criar | Executa o AWS CLI v2 contra o LocalStack (seção 4.8) |
| `scripts/publicar-evento-teste.sh` | criar | Publica eventos de teste (seção 4.9) |
| `Directory.Packages.props` | alterar | Inclui `Amazon.Lambda.KafkaEvents`, na versão estável mais recente |
| `src/MotorCredito.Lambda.ProcessadorProposta/MotorCredito.Lambda.ProcessadorProposta.csproj` | alterar | Referência ao pacote `Amazon.Lambda.KafkaEvents` |
| `src/MotorCredito.Lambda.ProcessadorProposta/Function.cs` | alterar | Handler recebe `KafkaEvent` (seção 4.10) |
| `src/MotorCredito.Lambda.DespachanteNotificacao/MotorCredito.Lambda.DespachanteNotificacao.csproj` | alterar | Referência ao pacote `Amazon.Lambda.KafkaEvents` |
| `src/MotorCredito.Lambda.DespachanteNotificacao/Function.cs` | alterar | Handler recebe `KafkaEvent` (seção 4.10) |
| `tests/MotorCredito.Lambda.ProcessadorProposta.Tests/FunctionTests.cs` | alterar | Troca o teste do esqueleto pelos testes da seção 5.1 |
| `tests/MotorCredito.Lambda.DespachanteNotificacao.Tests/FunctionTests.cs` | alterar | Troca o teste do esqueleto pelos testes da seção 5.1 |
| `docs/adr/0005-validacao-do-localstack-e-cli-dos-scripts.md` | criar | **Só depois das VMs** (seção 4.11) |
| `docs/adr/0003-emulador-local-localstack.md` | alterar | **Só depois das VMs:** muda apenas a linha de status (seção 4.11) |
| `README.md` | alterar | Seções 7, 8, 9 e 11 (seção 4.12) |

**Não mudam:**

- a solution, que continua com 12 projetos; esta spec não cria nenhum `.csproj`;
- o `motor-regras-score` e o `consulta-proposta`, com seus testes;
- os testes de arquitetura;
- o `scripts/empacotar-lambdas.sh`;
- o `.gitignore`, que já ignora `.env` e `dist/`.

---

## 4. Implementação Detalhada

### 4.1 Serviços do `docker-compose.yml`

| Serviço | Imagem | Porta na máquina | Fica pronto quando | Depende de |
| --- | --- | --- | --- | --- |
| `kafka` | `apache/kafka` | nenhuma | O próprio CLI do Kafka responde ao broker (healthcheck) | — |
| `kafka-init` | a mesma imagem do `kafka` | nenhuma | Termina com código `0` | `kafka` saudável |
| `mongodb` | `mongo` | `127.0.0.1:27017` | O `mongosh` responde a um `ping` (healthcheck) | — |
| `akhq` | `tchiotludo/akhq` | `127.0.0.1:8080` | O container está rodando | `kafka` saudável |
| `localstack` | `localstack/localstack` | `127.0.0.1:4566` | O script de `ready.d` terminou com sucesso (healthcheck, seção 4.6.4) | `kafka-init` concluído com sucesso, `mongodb` saudável |

- Toda imagem usa uma **tag fixa**, nunca `latest`:
  - para o Kafka, o MongoDB e o AKHQ, use a versão estável mais recente no momento da implementação;
  - para o LocalStack, use a tag da versão validada no `memory.md` (`2026.10.8`). Se essa tag não existir no Docker Hub, use a tag da imagem já baixada na máquina (`docker image ls localstack/localstack`) e registre o desvio no relatório final.
- Nenhum serviço usa volume nomeado nem volume de dados.

### 4.2 Projeto e rede

- O compose define `name: motor-credito` no topo.
- A rede padrão se chama `motor-credito`, com nome fixo. Os containers das Lambdas, criados pelo LocalStack, entram nessa rede pela variável `LAMBDA_DOCKER_NETWORK`. É assim que eles resolvem `kafka` e `mongodb`.

### 4.3 `.env.example`

Conteúdo completo, nesta ordem:

```text
# Copie para .env (cp .env.example .env) e preencha o que estiver vazio.
# O .env nunca é commitado.

# --- LocalStack ---
# Token da sua conta no LocalStack (app.localstack.cloud). Obrigatório.
LOCALSTACK_AUTH_TOKEN=
# Endpoint do LocalStack visto da sua máquina (usado por scripts/aws-local.sh)
LOCALSTACK_ENDPOINT=http://localhost:4566
# Região e credenciais fictícias aceitas pelo LocalStack. Nunca use credenciais reais aqui.
AWS_DEFAULT_REGION=us-east-1
AWS_ACCESS_KEY_ID=test
AWS_SECRET_ACCESS_KEY=test

# --- Lambdas ---
# Arquitetura dos pacotes das Lambdas: x86_64 (padrão) ou arm64
LAMBDA_ARCHITECTURE=x86_64
# Nomes das funções no LocalStack
FUNCAO_PROCESSADOR_PROPOSTA=processador-proposta
FUNCAO_MOTOR_REGRAS_SCORE=motor-regras-score
FUNCAO_DESPACHANTE_NOTIFICACAO=despachante-notificacao
FUNCAO_CONSULTA_PROPOSTA=consulta-proposta

# --- Kafka ---
# Endereço do broker dentro da rede do compose (Lambdas, ESM e AKHQ). Deve apontar para o serviço kafka.
KAFKA_BOOTSTRAP_SERVERS=kafka:9092
# Partições de cada tópico, criadas pelo serviço kafka-init
KAFKA_PARTICOES_POR_TOPICO=3
TOPICO_PROPOSTAS_RECEBIDAS=credito.propostas.recebidas
TOPICO_PROPOSTAS_AVALIADAS=credito.propostas.avaliadas

# --- MongoDB ---
# Endereço dentro da rede do compose. Da sua máquina, use mongodb://localhost:27017.
MONGODB_URI=mongodb://mongodb:27017
MONGODB_DATABASE=motor_credito
COLECAO_PROPOSTAS=propostas
COLECAO_AUDITORIA_PROPOSTAS=auditoria_propostas
```

No compose:

- Toda variável é obrigatória, com a sintaxe `${VARIAVEL:?mensagem}`. A mensagem diz que a variável falta no `.env` e manda comparar o arquivo com o `.env.example`.
- A única exceção é `LAMBDA_ARCHITECTURE`, que usa `${LAMBDA_ARCHITECTURE:-x86_64}` para manter o mesmo padrão do script de empacotamento (spec 01, EC-02).

### 4.4 Kafka em modo KRaft

| Configuração | Valor |
| --- | --- |
| Papéis do nó | `broker,controller`, com um único nó (id `1`) |
| Listener interno | Nome `INTERNO`, porta `9092`, `PLAINTEXT`. É anunciado como o valor de `KAFKA_BOOTSTRAP_SERVERS`. |
| Listener do controller | Nome `CONTROLLER`, porta `9093` |
| Listener entre brokers | `INTERNO` |
| Criação automática de tópicos | Desligada (RN-04) |
| Fator de replicação dos tópicos internos | `1` (offsets e transações) |
| Atraso inicial de rebalance do grupo | `0` |

O AKHQ se conecta ao broker por `KAFKA_BOOTSTRAP_SERVERS`, em uma conexão chamada `motor-credito`.

### 4.5 `infra/kafka/criar-topicos.sh` e serviço `kafka-init`

- O arquivo é montado somente leitura no `kafka-init` e roda com o `kafka-topics.sh` da própria imagem.
- Para cada tópico (`TOPICO_PROPOSTAS_RECEBIDAS` e `TOPICO_PROPOSTAS_AVALIADAS`), o script roda o comando de criação com:
  - `--if-not-exists`;
  - `--partitions`, com o valor de `KAFKA_PARTICOES_POR_TOPICO`;
  - `--replication-factor 1`.
- Ao final, mostra a descrição dos dois tópicos.
- Se uma variável estiver faltando ou se qualquer comando falhar, o script termina com código diferente de zero. O compose recebe só as variáveis que o script usa.

### 4.6 LocalStack e `01-criar-recursos.sh`

#### 4.6.1 Serviço `localstack`

- **Variáveis de ambiente:**
  - `LOCALSTACK_AUTH_TOKEN` e `AWS_DEFAULT_REGION`;
  - `LAMBDA_DOCKER_NETWORK=motor-credito`;
  - as variáveis que o script de inicialização usa: `LAMBDA_ARCHITECTURE`, `FUNCAO_*`, `TOPICO_*`, `KAFKA_BOOTSTRAP_SERVERS`, `MONGODB_URI`, `MONGODB_DATABASE` e `COLECAO_*`.
- **Volumes:**
  - o socket do Docker (`/var/run/docker.sock`), que o LocalStack precisa para criar os containers das Lambdas;
  - `./infra/localstack/init/ready.d` em `/etc/localstack/init/ready.d`, somente leitura;
  - `./dist` em `/opt/motor-credito/dist`, somente leitura.

#### 4.6.2 Parâmetros fixos das Lambdas

| Função (variável) | ZIP | Timeout | Memória |
| --- | --- | --- | --- |
| `FUNCAO_MOTOR_REGRAS_SCORE` | `motor-regras-score.zip` | 15 s | 512 MB |
| `FUNCAO_PROCESSADOR_PROPOSTA` | `processador-proposta.zip` | 60 s | 512 MB |
| `FUNCAO_DESPACHANTE_NOTIFICACAO` | `despachante-notificacao.zip` | 30 s | 512 MB |
| `FUNCAO_CONSULTA_PROPOSTA` | `consulta-proposta.zip` | 15 s | 512 MB |

- O timeout do processador é maior que o do motor, somado à latência da chamada (ADR 0001, item 4). Os valores são altos porque o *cold start* do .NET no LocalStack é lento, principalmente com emulação `x86_64` em Mac com Apple Silicon.
- Os nomes dos ZIPs são os do `empacotar-lambdas.sh` (spec 01) e não dependem do nome da função.
- Os dois ESMs usam lote de tamanho `10`.

#### 4.6.3 Variáveis de ambiente de cada Lambda

| Lambda | Variáveis |
| --- | --- |
| `motor-regras-score` | nenhuma |
| `processador-proposta` | `KAFKA_BOOTSTRAP_SERVERS`, `TOPICO_PROPOSTAS_AVALIADAS`, `MONGODB_URI`, `MONGODB_DATABASE`, `COLECAO_PROPOSTAS`, `FUNCAO_MOTOR_REGRAS_SCORE` |
| `despachante-notificacao` | `MONGODB_URI`, `MONGODB_DATABASE`, `COLECAO_AUDITORIA_PROPOSTAS` |
| `consulta-proposta` | `MONGODB_URI`, `MONGODB_DATABASE`, `COLECAO_PROPOSTAS`, `COLECAO_AUDITORIA_PROPOSTAS` |

- As variáveis já são criadas nesta spec para que as specs 06 a 09 só precisem lê-las.
- O script envia o `--environment` no formato JSON, que aceita valores com vírgula.
- Nenhuma Lambda recebe `LOCALSTACK_AUTH_TOKEN` nem as credenciais AWS.

#### 4.6.4 Sequência do script

1. Cabeçalho `#!/usr/bin/env bash` e `set -euo pipefail`. O script não usa `set -x`.
2. Confere se o `awslocal` existe e se todas as variáveis da seção 4.6.1 estão preenchidas. Se faltar alguma, o script para com uma mensagem que cita o nome da variável, sem mostrar valores.
3. Confere se os quatro ZIPs existem em `/opt/motor-credito/dist`. Se faltar algum, o script para com a mensagem: `Pacote <arquivo> não encontrado. Rode ./scripts/empacotar-lambdas.sh e recrie o container do LocalStack.`
4. Cria a role `motor-credito-lambda`, com uma *trust policy* para `lambda.amazonaws.com`, e usa o ARN devolvido. O ARN não é montado à mão.
5. Para cada Lambda da tabela 4.6.2:
   1. cria a função com `create-function`, usando o handler da spec 01, `--runtime dotnet10`, `--architectures` com o valor de `LAMBDA_ARCHITECTURE`, timeout, memória e variáveis de ambiente;
   2. espera com `lambda wait function-active-v2`.
6. Cria os dois ESMs (seção 4.7) e espera cada um ficar com `State` igual a `Enabled`. A consulta é feita com `get-event-source-mapping`, a cada 2 segundos, por até 120 segundos. Se o tempo acabar, o script falha e mostra o último estado.
7. Cria a Function URL do `consulta-proposta` com `--auth-type NONE` e adiciona a permissão `lambda:InvokeFunctionUrl` para o principal `*` com `--function-url-auth-type NONE`, como na AWS real.
8. Mostra um resumo com o nome de cada função, cada ESM (tópico e estado) e a Function URL. O resumo nunca inclui variáveis de ambiente.

O healthcheck do `localstack` consulta `http://localhost:4566/_localstack/init/ready` e só passa quando o script terminou com sucesso. O comando usa só ferramentas que já existem na imagem. O healthcheck tolera alguns minutos na primeira subida (EC-05).

O script roda **uma vez** por container do LocalStack. Para recriar os recursos, recrie o container.

### 4.7 Criação do ESM: variantes da prova

| Variante | Como cria o ESM | Quando usar |
| --- | --- | --- |
| **A** (padrão) | `create-event-source-mapping` com `--topics`, `--function-name`, `--starting-position TRIM_HORIZON`, `--batch-size 10` e `--self-managed-event-source` com `KAFKA_BOOTSTRAP_SERVERS`. Sem `--source-access-configuration`. | Sempre começar por ela. |
| **B** | Igual à A, mais um segredo no Secrets Manager com usuário e senha fictícios e `--source-access-configuration Type=SASL_SCRAM_512_AUTH,URI=<arn do segredo>`, como no exemplo da documentação do LocalStack. O Kafka continua em `PLAINTEXT`. | Só se o LocalStack recusar a variante A por falta de autenticação (EC-01). O usuário e a senha fictícios entram no `.env.example` como `KAFKA_ESM_USUARIO` e `KAFKA_ESM_SENHA`. |

A ADR 0005 registra a variante que funcionou.

### 4.8 `scripts/aws-local.sh`

- Uso: `./scripts/aws-local.sh <comando do aws cli>`. Por exemplo: `./scripts/aws-local.sh lambda list-functions`. Sem argumentos, o script mostra o uso e termina com código diferente de zero.
- Carrega o `.env` da raiz, se ele existir, dentro do próprio processo.
- Exige `LOCALSTACK_ENDPOINT`, `AWS_DEFAULT_REGION`, `AWS_ACCESS_KEY_ID` e `AWS_SECRET_ACCESS_KEY`. Se faltar alguma, para com uma mensagem que cita o nome da variável e manda comparar o `.env` com o `.env.example`.
- Confere se o `aws` existe e se `aws --version` começa com `aws-cli/2`. Se não, para e mostra como instalar o AWS CLI v2.
- Antes de executar:
  - remove `AWS_PROFILE`, `AWS_DEFAULT_PROFILE` e `AWS_SESSION_TOKEN` do ambiente (RN-10);
  - define `AWS_PAGER` vazio, para a saída não ficar presa num paginador.
- Executa `aws --endpoint-url "$LOCALSTACK_ENDPOINT"` com os argumentos recebidos, usando `exec`, para que o código de saída seja o do AWS CLI.

### 4.9 `scripts/publicar-evento-teste.sh`

- **Uso:** `./scripts/publicar-evento-teste.sh [--id <idProposta>] [--avaliada] [--arquivo <caminho>] [--ajuda]`

| Opção | Efeito |
| --- | --- |
| nenhuma | Publica um `PropostaRecebidaEvent` válido em `TOPICO_PROPOSTAS_RECEBIDAS`, com o `idProposta` `PROP-2026-001` |
| `--id <idProposta>` | Usa esse `idProposta` na chave e no corpo do evento |
| `--avaliada` | Publica um `PropostaAvaliadaEvent` válido em `TOPICO_PROPOSTAS_AVALIADAS` |
| `--arquivo <caminho>` | Publica o conteúdo do arquivo sem alterar nada, no tópico escolhido (recebidas por padrão, ou avaliadas com `--avaliada`). A chave é o `--id`. Serve para mensagens inválidas nas specs 07 e 08. |
| `--ajuda` | Mostra o uso e termina com código `0` |

- **Corpo do evento recebido**, em uma linha:

  ```json
  {"idProposta":"<id>","documentoCpf":"12345678901","valorSolicitado":25000,"rendaMensal":8000}
  ```

- **Corpo do evento avaliado**, em uma linha. O `avaliadoEm` é a hora atual em UTC, no formato `yyyy-MM-ddTHH:mm:ss.000Z`, gerado com `date -u`; o `date` do macOS não tem `%N`.

  ```json
  {"idProposta":"<id>","decisao":"APROVADA","pontuacaoScore":750,"faixaRisco":"BAIXO","limiteAprovado":25000,"avaliadoEm":"<agora>"}
  ```

- **Validações:** todas acontecem antes de publicar, e qualquer falha termina com código diferente de zero.
  - O `idProposta` segue a regra da RN-07 da spec 02: de 1 a 64 caracteres, só letras e dígitos ASCII, `-` e `_`. A regra também garante que o separador de chave nunca aparece no id.
  - O `--arquivo` precisa existir e ter exatamente uma linha não vazia, porque o produtor do console publica uma mensagem por linha.
  - O serviço `kafka` precisa estar rodando (`docker compose ps`). Se não estiver, o script mostra: `Kafka não está rodando. Suba o ambiente com docker compose up -d --wait.`
  - Opção desconhecida: o script mostra o uso.
- **Publicação:** `docker compose exec -T kafka`, com o `kafka-console-producer.sh` da imagem, `--bootstrap-server` igual a `KAFKA_BOOTSTRAP_SERVERS`, `parse.key=true` e `key.separator` igual a `|`.
- **Saída:** `Evento publicado em <tópico> com chave <id>.` O script não mostra o corpo publicado.

### 4.10 Esqueleto das Lambdas acionadas por ESM

Vale para `MotorCredito.Lambda.ProcessadorProposta` e `MotorCredito.Lambda.DespachanteNotificacao`:

- Assinatura: `public string FunctionHandler(KafkaEvent evento, ILambdaContext contexto)`.
- O serializador continua sendo o `DefaultLambdaJsonSerializer` (spec 01, seção 4.4). A troca para o *source generator* acontece nas specs 07 e 08.
- Para cada registro de `evento.Records`, que é um dicionário de tópico-partição para uma lista de registros, a Lambda registra com `contexto.Logger.LogInformation`:
  `<nome-da-funcao>: registro recebido (topico=<topico>, particao=<particao>, offset=<offset>)`
- No final, registra `<nome-da-funcao>: lote com <n> registro(s)` e devolve o mesmo texto.
- Um `Records` nulo ou vazio conta como zero registros, sem exceção.
- A Lambda não lê `Key`, `Value` nem `Headers` (RN-08).
- O formato do log é provisório e vai ser trocado pelo da spec 05.

### 4.11 ADR 0005 e status da ADR 0003 (depois das VMs)

`docs/adr/0005-validacao-do-localstack-e-cli-dos-scripts.md`, no mesmo formato das outras ADRs, com:

- **Status** `Aceita` e a data da implementação.
- **Contexto:** as condições da ADR 0003 (itens 3 e 4) e a pendência sobre `awslocal` e `lstk`.
- **Decisão:**
  1. o ESM com Kafka *self-managed* funciona no plano Hobby, na variante A ou B, com a versão do LocalStack usada;
  2. a escolha de linha de comando da RN-09.
- **Alternativas consideradas:**

  | Alternativa | Por que não agora |
  | --- | --- |
  | `lstk` | Exige instalar mais uma ferramenta e fazer login. É a ferramenta recomendada pelo LocalStack e pode ser reavaliada. |
  | `awslocal` na máquina | Foi descontinuado. |
  | `aws --endpoint-url` digitado à mão | Repetitivo, e é fácil errar e acabar usando credenciais reais. |

- **Consequências** e **Quando revisitar:** quando o `lstk` estiver instalado por padrão nas máquinas do time, ou se o AWS Emulator passar a cobrir Lambda e ESM com Kafka.

Na ADR 0003, muda **só** a linha de status (spec 00, EC-05):

```text
- **Status:** Aceita, confirmada pela [ADR 0005](./0005-validacao-do-localstack-e-cli-dos-scripts.md)
```

No `memory.md`:

- saem as pendências do ESM e da escolha entre `awslocal` e `lstk`;
- entra a pendência `Confirmar se o uso se enquadra no plano Hobby do LocalStack (ADR 0003, item 5)`;
- as ferramentas validadas passam a incluir o AWS CLI v2 e as versões das imagens.

### 4.12 README

As seções não são renumeradas.

- **Seção 7:** inclui `infra/kafka/` (`# criação dos tópicos`) na árvore. O comentário de `ready.d` passa a ser `# script que cria Lambdas, ESMs e Function URL no LocalStack`.
- **Seção 8:** a linha opcional do `awslocal` é trocada por `AWS CLI v2 (usado por scripts/aws-local.sh)`.
- **Seção 9:**
  - **Passo 1:** acrescenta que, ao atualizar o projeto, o `.env` deve ter todas as variáveis do `.env.example`.
  - **Passo 3:** o comando passa a ser `docker compose up -d --wait`. O texto diz que o serviço `kafka-init` cria os tópicos, que o script de `ready.d` cria as Lambdas, os ESMs e a Function URL, e que a primeira subida pode levar alguns minutos.
  - **Passo 4:** os comandos passam a usar `./scripts/aws-local.sh` no lugar de `awslocal`.
  - **Novo Passo 5, "Atualizar as Lambdas e desligar":** `./scripts/empacotar-lambdas.sh && docker compose up -d --force-recreate --wait localstack` para atualizar, e `docker compose down` para desligar. O texto avisa que recriar o LocalStack faz os ESMs lerem os tópicos desde o início (EC-07).
- **Seção 11:**
  - **Cenário 1:** acrescenta a alternativa `./scripts/publicar-evento-teste.sh`.
  - **Cenário 2:** troca `awslocal` por `./scripts/aws-local.sh`.
  - O resto da seção fica para a spec 09.

---

## 5. Testes

### 5.1 Testes automatizados

Em cada projeto de teste, `MotorCredito.Lambda.ProcessadorProposta.Tests` e `MotorCredito.Lambda.DespachanteNotificacao.Tests`, o teste do esqueleto da spec 01 é **substituído** por:

| Teste | Tipo | Cobre |
| --- | --- | --- |
| `Deve_retornar_quantidade_de_registros_Quando_lote_tem_registros` | unitário | RN-08 |
| `Deve_retornar_zero_registros_Quando_lote_nao_tem_registros` | unitário | RN-08, EC-09 |
| `Deve_registrar_topico_particao_e_offset_Quando_registro_e_recebido` | unitário | RN-08 |
| `Deve_nao_registrar_chave_nem_valor_Quando_registro_e_recebido` | unitário | RN-08, RN-03 |
| `Deve_contar_registro_sem_excecao_Quando_valor_nao_e_json` | unitário | EC-08 |

- `Deve_retornar_quantidade_de_registros...` é um `[Theory]` com dois casos: 1 registro, e 3 registros em 2 partições.
- `Deve_retornar_zero_registros...` é um `[Theory]` com dois casos: `Records` nulo e `Records` vazio.
- O `ILambdaContext` e o `ILambdaLogger` são mocks do NSubstitute. As mensagens de log são verificadas pelas chamadas recebidas pelo logger.
- No teste de chave e valor, a chave é `PROP-2026-001` e o valor é o JSON do evento recebido com o CPF `12345678901`. Nenhuma mensagem de log pode conter a chave nem o CPF.

Os testes atuais do motor, da consulta, do domínio e de arquitetura continuam passando sem alteração. O teste da solution continua esperando 12 projetos (CA-01).

### 5.2 Verificações manuais

A pessoa que implementa roda as VMs **na ordem**, na raiz do repositório, com o `.env` preenchido.

| ID | Comando | Resultado esperado | Cobre |
| --- | --- | --- | --- |
| VM-01 | `for f in infra/kafka/*.sh infra/localstack/init/ready.d/*.sh scripts/*.sh; do bash -n "$f" \|\| echo "erro: $f"; done` | Nenhuma saída | RN-12 |
| VM-02 | `ls -l infra/kafka/*.sh infra/localstack/init/ready.d/*.sh scripts/*.sh` e `git check-attr eol -- scripts/aws-local.sh` | Todos com `x` na permissão; `eol: lf` | RN-12, EC-14 |
| VM-03 | `for v in $(grep -oE '\$\{[A-Z0-9_]+' docker-compose.yml \| tr -d '${' \| sort -u); do grep -q "^$v=" .env.example \|\| echo "faltando: $v"; done` | Nenhuma saída | RN-02, CA-12 |
| VM-04 | `grep '^LOCALSTACK_AUTH_TOKEN=' .env.example` | `LOCALSTACK_AUTH_TOKEN=`, sem valor | RN-03, CA-12 |
| VM-05 | `LOCALSTACK_AUTH_TOKEN= docker compose up -d; echo $?` | Erro citando `LOCALSTACK_AUTH_TOKEN`, código diferente de `0` e nenhum container criado | RN-03, CA-09, EC-03 |
| VM-06 | `TOPICO_PROPOSTAS_RECEBIDAS= docker compose up -d; echo $?` | Erro citando `TOPICO_PROPOSTAS_RECEBIDAS` e código diferente de `0` | RN-02, EC-04 |
| VM-07 | `./scripts/empacotar-lambdas.sh && docker compose up -d --wait; echo $?`, e depois `docker compose ps -a --format "{{.Service}} {{.State}} {{.Ports}}"` | Código `0`. `kafka`, `mongodb`, `akhq` e `localstack` com estado `running`; `kafka-init` com estado `exited` (código `0`). Toda porta publicada começa com `127.0.0.1`, e o `kafka` não publica porta. A primeira vez pode levar alguns minutos. | RN-01, RN-13, CA-02, EC-05 |
| VM-08 | `docker compose exec kafka /opt/kafka/bin/kafka-topics.sh --bootstrap-server kafka:9092 --describe` | Os dois tópicos, com `PartitionCount: 3` e `ReplicationFactor: 1` | RN-04, CA-03 |
| VM-09 | `docker compose exec kafka /opt/kafka/bin/kafka-configs.sh --bootstrap-server kafka:9092 --entity-type brokers --entity-name 1 --describe --all \| grep auto.create.topics.enable` | `auto.create.topics.enable=false` | RN-04, CA-03 |
| VM-10 | `./scripts/aws-local.sh lambda list-functions --query "Functions[].[FunctionName,Runtime,Architectures[0],Handler,Timeout,MemorySize]" --output table` | 4 linhas com os valores da tabela 4.6.2, `dotnet10`, a arquitetura do `.env` e os handlers da spec 01 | RN-05, RN-09, CA-04 |
| VM-11 | `./scripts/aws-local.sh lambda get-function-configuration --function-name <nome> --query Environment.Variables`, para cada uma das 4 funções | Exatamente as variáveis da tabela 4.6.3; nenhuma com token ou credencial | RN-03, RN-05, CA-04 |
| VM-12 | `./scripts/aws-local.sh lambda invoke --function-name motor-regras-score --cli-binary-format raw-in-base64-out --payload '"ping"' /tmp/motor.json && cat /tmp/motor.json` | `"motor-regras-score: esqueleto"` | RN-06, CA-05 |
| VM-13 | `./scripts/aws-local.sh lambda list-event-source-mappings --query "EventSourceMappings[].[FunctionArn,Topics[0],State,StartingPosition]" --output table` | 2 linhas: processador com o tópico de recebidas e despachante com o tópico de avaliadas, ambos `Enabled` e `TRIM_HORIZON` | RN-06, CA-06, EC-01 |
| VM-14 | **Prova do ESM.** `./scripts/publicar-evento-teste.sh --id PROP-VM-14`; esperar 30 s; `./scripts/aws-local.sh logs tail /aws/lambda/processador-proposta --since 10m` | Uma linha `registro recebido` com o tópico de recebidas, a partição e o offset, e uma linha `lote com 1 registro(s)`. Nenhuma linha contém `12345678901`. | RN-07, RN-08, RN-11, CA-07, EC-02 |
| VM-15 | `./scripts/publicar-evento-teste.sh --avaliada --id PROP-VM-15`; esperar 30 s; `./scripts/aws-local.sh logs tail /aws/lambda/despachante-notificacao --since 10m` | As mesmas linhas da VM-14, com o tópico de avaliadas | RN-07, RN-08, RN-11, CA-07 |
| VM-16 | `./scripts/aws-local.sh lambda get-function-url-config --function-name consulta-proposta --query "[FunctionUrl,AuthType]"` | Uma URL `http://...lambda-url...localstack.cloud:4566/` e `NONE` | RN-06, CA-08 |
| VM-17 | `t="$(sed -n 's/^LOCALSTACK_AUTH_TOKEN=//p' .env)"; docker compose logs 2>&1 \| grep -cF "$t"; unset t` | `0` | RN-03, CA-09 |
| VM-18 | `./scripts/publicar-evento-teste.sh --id 'PROP 1\|x'; echo $?` | Mensagem de `idProposta` inválido e código diferente de `0` | RN-11, CA-10, EC-10 |
| VM-19 | `printf 'a\nb\n' > /tmp/duas.txt; ./scripts/publicar-evento-teste.sh --arquivo /tmp/duas.txt; echo $?`, e depois `printf 'nao-e-json\n' > /tmp/ruim.txt; ./scripts/publicar-evento-teste.sh --id PROP-VM-19 --arquivo /tmp/ruim.txt`; esperar 30 s e ver o log do processador | O primeiro termina com erro e código diferente de `0`. O segundo publica, e o log mostra `lote com 1 registro(s)` **uma única vez** para esse offset, sem nova tentativa. | CA-10, EC-08, EC-11 |
| VM-20 | `AWS_PROFILE=nao-existe AWS_SESSION_TOKEN=falso ./scripts/aws-local.sh lambda list-functions --query "length(Functions)"` | `4` | RN-10, CA-11, EC-13 |
| VM-21 | `docker compose up -d --force-recreate --wait localstack; echo $?`; esperar 30 s; ver o log do processador | Código `0`. O log mostra de novo os registros das VMs 14 e 19, porque o novo ESM lê desde o início. | EC-06, EC-07 |
| VM-22 | `mv dist dist.bak && docker compose up -d --force-recreate --wait localstack; echo $?`; `docker compose logs localstack \| grep empacotar-lambdas`; depois `mv dist.bak dist && docker compose up -d --force-recreate --wait localstack` | Código diferente de `0` e a mensagem da seção 4.6.4, passo 3. Depois de restaurar a pasta, a subida volta a passar. | RN-05, EC-12 |
| VM-23 | `docker compose stop kafka && ./scripts/publicar-evento-teste.sh; echo $?`; depois `docker compose down` | Mensagem `Kafka não está rodando...` e código diferente de `0` | RN-11, CA-10, EC-15 |
| VM-24 | Ler as seções 7, 8, 9 e 11 do README | Mudanças da seção 4.12 aplicadas; nenhuma seção renumerada | CA-14 |
| VM-25 | Ler a ADR 0005, a linha de status da ADR 0003 e as pendências do `memory.md` | Conforme a seção 4.11 | RN-07, RN-09, CA-13 |

---

## 6. Critérios de Aceitação (CA)

- **CA-01** — `dotnet build` termina sem erros e sem warnings, `dotnet test` passa, e a solution continua com 12 projetos.
- **CA-02** — `docker compose up -d --wait` termina com código `0`, com todos os serviços no estado da VM-07.
- **CA-03** — Os dois tópicos existem com o número de partições do `.env`, e a criação automática de tópicos está desligada.
- **CA-04** — As quatro Lambdas existem com runtime `dotnet10`, a arquitetura do `.env`, os handlers da spec 01, os parâmetros da tabela 4.6.2 e as variáveis da tabela 4.6.3.
- **CA-05** — A invocação direta do `motor-regras-score` devolve o texto do esqueleto.
- **CA-06** — Os dois ESMs existem, com estado `Enabled` e posição inicial `TRIM_HORIZON`.
- **CA-07** — Uma mensagem publicada no tópico de recebidas aciona o `processador-proposta`, e uma mensagem no tópico de avaliadas aciona o `despachante-notificacao`. Os logs mostram tópico, partição e offset, e nunca a chave nem o valor.
- **CA-08** — O `consulta-proposta` tem Function URL com `AuthType` `NONE`.
- **CA-09** — Sem token, o compose não sobe. Com token, o valor dele não aparece em nenhum log.
- **CA-10** — O `publicar-evento-teste.sh` publica eventos válidos e recusa `idProposta` inválido, arquivo inválido e Kafka parado.
- **CA-11** — O `aws-local.sh` funciona e ignora credenciais AWS reais da sessão.
- **CA-12** — O `.env.example` documenta todas as variáveis usadas pelo compose e pelos scripts, com o token vazio.
- **CA-13** — A ADR 0005 existe, a ADR 0003 teve só o status alterado, e o `memory.md` reflete a seção 4.11.
- **CA-14** — As seções 7, 8, 9 e 11 do README refletem a seção 4.12.

---

## 7. Non-Goals

- **Plano B da ADR 0003 (container *poller*).** Esta spec não implementa o plano B. Se a prova falhar, vale o EC-02.
- **Lógica das Lambdas.** As Lambdas não decodificam o `KafkaEvent`, não validam o payload, não acessam o MongoDB, não publicam no Kafka e não chamam o motor: specs 06 a 09.
- **Resposta HTTP da Function URL.** O `consulta-proposta` ainda é o esqueleto que recebe `string`, então uma chamada HTTP a ele não devolve uma resposta útil. A resposta é definida na spec 09.
- **Índices e coleções do MongoDB.** Os índices são criados na spec 04; as coleções nascem no primeiro uso.
- **Formato definitivo dos logs:** spec 05.
- **Persistência entre subidas:** não há volumes, nem persistência do LocalStack.
- **Acesso ao Kafka pela máquina:** o Kafka não é exposto; o acesso é pelo AKHQ e pelo script.
- **Autenticação no MongoDB e no Kafka.** O Kafka continua em `PLAINTEXT` mesmo na variante B.
- **Reexecução do script de `ready.d` no mesmo LocalStack.** O script roda uma vez por container.
- **Licença do LocalStack.** Esta spec não decide se o uso se enquadra no plano Hobby; isso continua como pendência no `memory.md`.
- **Edição das specs 01 e 02.** Elas não são alteradas; a RN-08 desta spec vale no lugar da RN-06 da spec 01 para as duas Lambdas citadas.

---

## 8. Edge Cases

- **EC-01 — O LocalStack recusa o ESM por falta de autenticação (variante A).** A implementação troca para a variante B (seção 4.7), com as duas variáveis novas no `.env.example`, e repete da VM-13 à VM-15.
- **EC-02 — O ESM não funciona nas duas variantes.** A implementação para e **não** fecha a spec. O relatório traz o erro exato e a versão do LocalStack. A spec volta para `Rascunho` e é corrigida para o plano B da ADR 0003 antes de continuar (spec 00, RN-01).
- **EC-03 — `LOCALSTACK_AUTH_TOKEN` vazio ou ausente.** O compose recusa a subida, com uma mensagem que cita a variável, antes de criar qualquer container.
- **EC-04 — `.env` desatualizado, com alguma variável faltando.** O compose recusa a subida, com uma mensagem que cita a variável e manda comparar com o `.env.example`.
- **EC-05 — Primeira subida lenta.** O download da imagem do runtime `dotnet10` e a emulação `x86_64` podem levar minutos. O healthcheck do LocalStack e os timeouts da tabela 4.6.2 toleram isso.
- **EC-06 — Mensagem publicada antes de o ESM existir.** Com `TRIM_HORIZON`, ela é processada quando o ESM fica `Enabled`.
- **EC-07 — LocalStack recriado com mensagens nos tópicos.** O novo ESM lê os tópicos desde o início e reprocessa tudo. Isso é esperado; a idempotência da ADR 0004 é implementada nas specs 04, 07 e 08.
- **EC-08 — Mensagem que não é JSON.** O esqueleto conta o registro sem lançar exceção, então o ESM não fica preso tentando de novo o mesmo offset.
- **EC-09 — Lote com `Records` nulo ou vazio.** O esqueleto devolve `lote com 0 registro(s)`, sem exceção.
- **EC-10 — `--id` fora da regra da spec 02.** O script recusa antes de publicar.
- **EC-11 — `--arquivo` inexistente, vazio ou com mais de uma linha.** O script recusa antes de publicar.
- **EC-12 — Pasta `dist/` ou algum ZIP ausente.** O script de `ready.d` falha com a mensagem da seção 4.6.4, o healthcheck do LocalStack não passa e o `docker compose up -d --wait` termina com código diferente de zero.
- **EC-13 — Credenciais AWS reais na sessão do terminal.** O `aws-local.sh` ignora essas credenciais e usa só as do `.env`, sempre com o endpoint do LocalStack.
- **EC-14 — Script salvo com fim de linha CRLF.** O `.gitattributes` força LF nos `.sh`, porque um script com CRLF falha dentro dos containers Linux.
- **EC-15 — Kafka parado ao publicar.** O script avisa que o ambiente não está de pé e termina com código diferente de zero.