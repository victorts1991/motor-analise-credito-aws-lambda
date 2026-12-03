# Spec 04 — Idempotência, Resiliência e Tratamento de Falhas

- **Status:** Implementada
- **Objetivo:** implementar a persistência no MongoDB com as garantias da ADR 0004: modelo BSON, índices únicos, repositórios com operações idempotentes e a tabela de reprocessamento como regra pura de domínio. Também define a política de falhas que os handlers das specs 07 e 08 vão seguir. Nenhum handler usa este código ainda; ele é ligado nas specs 07 a 09.
- **Depende de:** [Spec 00](./00_especificacao-constituicao-e-convencoes.md), [Spec 01](./01_especificacao-estrutura-da-solution-e-empacotamento-dotnet.md), [Spec 02](./02_especificacao-contratos-de-eventos-e-modelo-de-dados.md), [Spec 03](./03_especificacao-ambiente-docker-e-localstack.md), [ADR 0001](../../docs/adr/0001-invocacao-sincrona-entre-lambdas.md), [ADR 0004](../../docs/adr/0004-idempotencia-e-publicacao-no-kafka.md), [ADR 0005](../../docs/adr/0005-poller-no-lugar-do-esm-e-cli-dos-scripts.md)

---

## 1. Regras de Negócio (RN)

- **RN-01 — Interfaces no domínio, implementação na infraestrutura.** As interfaces `IPropostaRepository` e `IAuditoriaRepository` ficam no `MotorCredito.Dominio`, sem nenhum tipo do MongoDB na assinatura. As implementações ficam no `MotorCredito.Infraestrutura`, que passa a ser o **único** projeto com `PackageReference` para `MongoDB.Driver`. O `MotorCredito.Dominio` continua sem pacotes (spec 00, RN-03).
- **RN-02 — Modelo BSON da spec 02.** Os documentos gravados seguem exatamente a tabela da seção 4.7 da spec 02:
  - campos em camelCase;
  - enums como texto, com os mesmos textos do JSON (`EM_PROCESSAMENTO`, `APROVADA`...);
  - valores monetários em `Decimal128`;
  - datas como `Date` UTC, com precisão de milissegundos;
  - `_id` como `ObjectId` gerado pelo MongoDB;
  - campos opcionais **ausentes** (não `null`) enquanto não existem.

  O mapeamento é feito por classes de documento próprias da infraestrutura (seção 4.4). As entidades do domínio não recebem atributos do MongoDB.
- **RN-03 — Índices únicos criados por código.** A coleção de propostas tem índice único em `idProposta`, e a de auditoria tem índice único composto em `idProposta` + `evento` (ADR 0004, item 1). Os índices são criados por `IndicesMongo.CriarAsync`, com nomes fixos. Chamar duas vezes não gera erro nem índice duplicado. As Lambdas chamam esse método na inicialização (specs 07 a 09).
- **RN-04 — Recebimento idempotente.** `RegistrarRecebimentoAsync` cria a proposta como `EM_PROCESSAMENTO` com uma única operação atômica: `FindOneAndUpdate` com `$setOnInsert`, `IsUpsert = true` e retorno do documento depois da operação. Se a proposta já existir, nada é alterado, e o método devolve o documento existente.
- **RN-05 — Decisão gravada uma única vez.** `RegistrarDecisaoAsync` só altera uma proposta que está em `EM_PROCESSAMENTO`: o status vira `APROVADA` ou `REPROVADA`, e score, faixa, limite e `avaliadoEm` são preenchidos na mesma operação. Se a proposta não existir ou já tiver decisão, nada muda e o método devolve `null`. Uma decisão gravada nunca é sobrescrita.
- **RN-06 — Publicação marcada uma única vez.** `MarcarPublicadaAsync` só preenche `publicadoEm` numa proposta com decisão (`APROVADA` ou `REPROVADA`) que ainda não tem `publicadoEm`. Nos outros casos nada muda, e o método devolve `false`. A primeira data gravada nunca é trocada.
- **RN-07 — Auditoria idempotente.** `RegistrarAsync` insere o registro. Se o índice único acusar chave duplicada (código `11000`), o método devolve `ResultadoRegistroAuditoria.JaExistia`, sem lançar exceção e sem gravar outro documento (ADR 0004, item 5).
- **RN-08 — Tabela de reprocessamento como regra pura.** `DecisorReprocessamento.Decidir(Proposta)` devolve a ação da tabela da ADR 0004 (item 3), sem I/O:

  | Estado da proposta | Ação (`AcaoReprocessamento`) |
  | --- | --- |
  | `EM_PROCESSAMENTO` | `AvaliarEPublicar` |
  | `APROVADA` ou `REPROVADA` sem `publicadoEm` | `SomentePublicar` |
  | `APROVADA` ou `REPROVADA` com `publicadoEm` | `IgnorarDuplicata` |

  A linha "não existe" da ADR fica coberta pela primeira: o processador sempre chama `RegistrarRecebimentoAsync` antes, e ele devolve a proposta recém-criada em `EM_PROCESSAMENTO`.
- **RN-09 — Invariantes da proposta.** Uma `Proposta` é consistente quando:
  - o `Status` é um valor definido do enum;
  - em `EM_PROCESSAMENTO`: `PontuacaoScore`, `FaixaRisco`, `LimiteAprovado`, `AvaliadoEm` e `PublicadoEm` são nulos;
  - em `APROVADA` ou `REPROVADA`: `PontuacaoScore`, `FaixaRisco`, `LimiteAprovado` e `AvaliadoEm` estão preenchidos, e `PublicadoEm` é opcional;
  - em `APROVADA`: `LimiteAprovado` é maior que zero;
  - em `REPROVADA`: `LimiteAprovado` é exatamente zero.

  O `DecisorReprocessamento` verifica as invariantes antes de decidir. Uma proposta inconsistente gera `PropostaInconsistenteException`, cuja mensagem tem o `idProposta` e a invariante violada, **nunca** o CPF.
- **RN-10 — Exceção base do projeto.** Esta spec cria `MotorCreditoException`, classe `abstract` em `MotorCredito.Dominio`. Toda exceção de domínio do projeto herda dela (spec 00, seção 4.4). A primeira é `PropostaInconsistenteException`.
- **RN-11 — Política de falhas.** Esta tabela é obrigatória para os handlers das specs 07 e 08. Esta spec só a define e não implementa handler nenhum.

  | Situação | Exemplo | Reação do handler |
  | --- | --- | --- |
  | Mensagem inválida | `LeitorDeContratos` devolve falha | Registra o erro (sem payload) e segue para a próxima mensagem do lote. **Não lança**, porque uma exceção travaria a partição para sempre (spec 03, EC-17). |
  | Mensagem já tratada | `Decidir` devolve `IgnorarDuplicata`, ou a auditoria devolve `JaExistia` | Registra como duplicata e segue. É sucesso. |
  | Falha transitória | MongoDB fora do ar, timeout, motor indisponível, publicação no Kafka falhou | **Lança** a exceção. O lote inteiro é entregue de novo pelo ESM (ou pelo *poller*), e as mensagens que já tinham sido tratadas viram `IgnorarDuplicata`. |
  | Dado inconsistente | `PropostaInconsistenteException` | **Lança.** A partição fica parada até alguém corrigir o dado; é melhor falhar à vista do que perder ou duplicar uma decisão. Não há fila de mensagens mortas (*dead-letter queue*) nesta POC. |

- **RN-12 — Sem retentativa manual.** Além das retentativas padrão do driver (`RetryWrites` e `RetryReads`, ligadas), nenhum código do projeto repete operações com laço ou atraso. Quem repete é a reentrega do lote (RN-11). A única exceção é a da RN-04, descrita no EC-02.
- **RN-13 — Conexão com o MongoDB.**
  - `ConfiguracaoMongo` lê, uma vez, as variáveis `MONGODB_URI`, `MONGODB_DATABASE`, `COLECAO_PROPOSTAS` e `COLECAO_AUDITORIA_PROPOSTAS`, que já existem no `.env.example` (spec 03). Variável ausente ou vazia gera exceção com o nome dela.
  - `FabricaClienteMongo` monta o `MongoClient` com `MaxConnectionPoolSize = 5` (o pool enxuto prometido na seção 2 do README), `ServerSelectionTimeout = 5 s` e `ConnectTimeout = 5 s`. Assim, um MongoDB fora do ar falha em segundos, e não nos 30 s padrão, que consumiriam metade do timeout do processador.
  - Criar o cliente **uma vez** por instância da Lambda é responsabilidade de quem compõe o handler (spec 00, RN-05; specs 07 a 09).
- **RN-14 — Datas em UTC e em milissegundos.**
  - `DatasUtc.TruncarParaMilissegundos` (no domínio) converte para UTC e descarta a fração abaixo de milissegundo.
  - Os repositórios só aceitam datas com `Offset` zero; senão, lançam `ArgumentException`.
  - Com isso, o instante gravado no MongoDB e o publicado no Kafka são iguais. Isso resolve a pendência do EC-18 da spec 02: a spec 07 usa esse método para `avaliadoEm` e `publicadoEm`.
- **RN-15 — Projeto de testes da infraestrutura.** Esta spec cria `MotorCredito.Infraestrutura.Tests`, que referencia só `MotorCredito.Infraestrutura`. A solution passa a ter **15 projetos**: 7 em `src/` e 8 em `tests/`. Os testes que acessam o MongoDB usam Testcontainers e são marcados com `Category=Integracao`.

---

## 2. Comportamento Esperado

Do ponto de vista do processador (spec 07), que vai usar estas peças:

1. Na inicialização da Lambda: lê a `ConfiguracaoMongo`, cria **um** `MongoClient` com a `FabricaClienteMongo` e chama `IndicesMongo.CriarAsync`.
2. Para cada mensagem válida do lote:
   1. `RegistrarRecebimentoAsync(evento, agora)` devolve a proposta, nova ou existente;
   2. `DecisorReprocessamento.Decidir(proposta)` devolve a ação:
      - **`AvaliarEPublicar`:** chama o motor, `RegistrarDecisaoAsync`, publica e `MarcarPublicadaAsync`;
      - **`SomentePublicar`:** publica a decisão já gravada e `MarcarPublicadaAsync`;
      - **`IgnorarDuplicata`:** registra como duplicata e segue.
3. Se o MongoDB cair no meio do lote, a exceção sobe, e o lote é entregue de novo. Na reentrega, as mensagens já concluídas viram `IgnorarDuplicata`, e as que estavam no meio do caminho continuam do ponto em que pararam.

Do ponto de vista do despachante (spec 08): `RegistrarAsync(registro)` devolve `Registrado` ou `JaExistia`, e os dois são sucesso.

Do ponto de vista da consulta (spec 09): `ObterAsync(idProposta)` e `ListarPorPropostaAsync(idProposta)`.

---

## 3. Arquivos e Onde Alterar

| Arquivo | Ação | O que muda |
| --- | --- | --- |
| `Directory.Packages.props` | alterar | Inclui `MongoDB.Driver` e `Testcontainers.MongoDb`, nas versões estáveis mais recentes |
| `src/MotorCredito.Dominio/Erros/MotorCreditoException.cs` | criar | Exceção base (RN-10) |
| `src/MotorCredito.Dominio/Erros/PropostaInconsistenteException.cs` | criar | RN-09 |
| `src/MotorCredito.Dominio/Tempo/DatasUtc.cs` | criar | RN-14 |
| `src/MotorCredito.Dominio/Propostas/IPropostaRepository.cs` | criar | Interface (seção 4.2) |
| `src/MotorCredito.Dominio/Propostas/AcaoReprocessamento.cs` | criar | Enum da RN-08 |
| `src/MotorCredito.Dominio/Propostas/DecisorReprocessamento.cs` | criar | RN-08 |
| `src/MotorCredito.Dominio/Propostas/TransicoesProposta.cs` | criar | Invariantes (RN-09) e status a partir da decisão |
| `src/MotorCredito.Dominio/Auditoria/IAuditoriaRepository.cs` | criar | Interface (seção 4.2) |
| `src/MotorCredito.Dominio/Auditoria/ResultadoRegistroAuditoria.cs` | criar | Enum da RN-07 |
| `src/MotorCredito.Infraestrutura/MotorCredito.Infraestrutura.csproj` | alterar | `PackageReference` para `MongoDB.Driver` |
| `src/MotorCredito.Infraestrutura/Mongo/ConfiguracaoMongo.cs` | criar | RN-13 |
| `src/MotorCredito.Infraestrutura/Mongo/FabricaClienteMongo.cs` | criar | RN-13 |
| `src/MotorCredito.Infraestrutura/Mongo/IndicesMongo.cs` | criar | RN-03 |
| `src/MotorCredito.Infraestrutura/Mongo/Documentos/PropostaDocumento.cs` | criar | RN-02 |
| `src/MotorCredito.Infraestrutura/Mongo/Documentos/RegistroAuditoriaDocumento.cs` | criar | RN-02 |
| `src/MotorCredito.Infraestrutura/Mongo/Documentos/TextosEnum.cs` | criar | Enum ↔ texto (seção 4.4) |
| `src/MotorCredito.Infraestrutura/Mongo/Documentos/MapeadorProposta.cs` | criar | Entidade ↔ documento |
| `src/MotorCredito.Infraestrutura/Mongo/Documentos/MapeadorAuditoria.cs` | criar | Entidade ↔ documento |
| `src/MotorCredito.Infraestrutura/Mongo/PropostaRepository.cs` | criar | RN-04, RN-05, RN-06 |
| `src/MotorCredito.Infraestrutura/Mongo/AuditoriaRepository.cs` | criar | RN-07 |
| `tests/MotorCredito.Dominio.Tests/Propostas/*.cs` | criar | Testes do decisor e das transições |
| `tests/MotorCredito.Dominio.Tests/Tempo/DatasUtcTests.cs` | criar | Testes da RN-14 |
| `tests/MotorCredito.Infraestrutura.Tests/` | criar | Projeto, testes unitários e de integração (seção 5) |
| `MotorAnaliseCredito.slnx` | alterar | Inclui `MotorCredito.Infraestrutura.Tests` em `/tests/` |
| `tests/MotorCredito.Arquitetura.Tests/SolutionTests.cs` | alterar | Espera 15 projetos (7 + 8) |
| `tests/MotorCredito.Arquitetura.Tests/ReferenciasEntreProjetosTests.cs` | alterar | `Infraestrutura.Tests` referencia só `Infraestrutura` |
| `tests/MotorCredito.Arquitetura.Tests/PacotesTests.cs` | alterar | `MongoDB.Driver` só no `MotorCredito.Infraestrutura` |
| `README.md` | alterar | Seção 10: os testes de integração precisam do Docker (seção 4.10) |

**Não mudam:**
- os handlers das Lambdas e o *poller*;
- o `docker-compose.yml`, o `.env.example` e os scripts;
- as ADRs: esta spec implementa a ADR 0004, sem mudar decisão nenhuma.

---

## 4. Implementação Detalhada

### 4.1 Erros e tempo (domínio)

- **`MotorCreditoException`** (`MotorCredito.Dominio.Erros`): `public abstract class`, herda de `Exception`, com os construtores `(string mensagem)` e `(string mensagem, Exception interna)`.
- **`PropostaInconsistenteException`** (`MotorCredito.Dominio.Erros`): `sealed`, herda de `MotorCreditoException`. Tem as propriedades `IdProposta` e `Invariante`, um texto curto e fixo como `"limiteAprovado deve ser zero quando REPROVADA"`. A mensagem é montada só com esses dois valores.
- **`DatasUtc`** (`MotorCredito.Dominio.Tempo`): classe `static` com:
  - `DateTimeOffset TruncarParaMilissegundos(DateTimeOffset data)`: converte para UTC e descarta os *ticks* abaixo de milissegundo;
  - `void ExigirUtc(DateTimeOffset data, string nomeParametro)`: lança `ArgumentException` (com o nome do parâmetro) se o `Offset` não for zero. É usado pelos repositórios.

### 4.2 Interfaces (domínio)

```csharp
// MotorCredito.Dominio.Propostas
public interface IPropostaRepository
{
    Task<Proposta> RegistrarRecebimentoAsync(PropostaRecebidaEvent evento, DateTimeOffset criadoEm, CancellationToken cancellationToken);
    Task<Proposta?> RegistrarDecisaoAsync(AvaliacaoScoreResponse resposta, DateTimeOffset avaliadoEm, CancellationToken cancellationToken);
    Task<bool> MarcarPublicadaAsync(string idProposta, DateTimeOffset publicadoEm, CancellationToken cancellationToken);
    Task<Proposta?> ObterAsync(string idProposta, CancellationToken cancellationToken);
}

// MotorCredito.Dominio.Auditoria
public interface IAuditoriaRepository
{
    Task<ResultadoRegistroAuditoria> RegistrarAsync(RegistroAuditoria registro, CancellationToken cancellationToken);
    Task<IReadOnlyList<RegistroAuditoria>> ListarPorPropostaAsync(string idProposta, CancellationToken cancellationToken);
}
```

- Os repositórios **não validam** o conteúdo dos eventos: isso já foi feito pelo `LeitorDeContratos` (spec 02). Eles só verificam argumentos nulos (`ArgumentNullException`) e datas fora de UTC (RN-14).
- **`ResultadoRegistroAuditoria`** (`MotorCredito.Dominio.Auditoria`): `Registrado = 1`, `JaExistia = 2`.
- **`AcaoReprocessamento`** (`MotorCredito.Dominio.Propostas`): `AvaliarEPublicar = 1`, `SomentePublicar = 2`, `IgnorarDuplicata = 3`. Esses dois enums não são serializados, então não levam atributos de JSON. Os valores começam em 1, como nos outros enums do projeto.

### 4.3 Regras puras (domínio)

**`TransicoesProposta`** (`MotorCredito.Dominio.Propostas`), classe `static`:

- `StatusProposta StatusDaDecisao(DecisaoCredito decisao)`: `Aprovada → Aprovada` e `Reprovada → Reprovada`. Um valor não definido gera `ArgumentOutOfRangeException`.
- `void VerificarConsistencia(Proposta proposta)`: verifica as invariantes da RN-09, na ordem em que aparecem lá, e lança `PropostaInconsistenteException` na primeira que falhar.

**`DecisorReprocessamento`** (`MotorCredito.Dominio.Propostas`), classe `static`:

- `AcaoReprocessamento Decidir(Proposta proposta)`: chama `VerificarConsistencia` e depois aplica a tabela da RN-08. Para `null`, lança `ArgumentNullException`.

### 4.4 Documentos e mapeamento (infraestrutura)

Namespace `MotorCredito.Infraestrutura.Mongo.Documentos`. As classes de documento são `sealed`, com `get; set;` (o driver precisa), e usam só atributos do driver:

| Atributo | Onde | Por quê |
| --- | --- | --- |
| `[BsonIgnoreExtraElements]` | nas duas classes | Campos desconhecidos são ignorados, como no JSON (spec 02, RN-11) |
| `[BsonId]` + `ObjectId Id` | nas duas classes | `_id` gerado pelo MongoDB |
| `[BsonElement("<nomeCamelCase>")]` | em todo campo | Nomes explícitos, sem convenção global registrada |
| `[BsonRepresentation(BsonType.Decimal128)]` | nos `decimal` e `decimal?` | Spec 00, seção 4.4 |
| `[BsonDateTimeOptions(Kind = DateTimeKind.Utc)]` | nos `DateTime` e `DateTime?` | Datas lidas sempre em UTC |
| `[BsonIgnoreIfNull]` | nos campos opcionais | Campo ausente, e não `null` (RN-02) |

- **Datas nos documentos são `DateTime`.** O `DateTimeOffset` não tem representação nativa no BSON: o driver o grava como um array ou um subdocumento. Os mapeadores convertem `DateTimeOffset` (UTC) para `DateTime` com `Kind = Utc`, e vice-versa.
- **Enums nos documentos são `string`.** A classe `internal static TextosEnum` faz a conversão nos dois sentidos para `StatusProposta`, `DecisaoCredito`, `FaixaRisco` e `TipoEventoAuditoria`, com os textos da tabela 4.3 da spec 02. Um texto desconhecido na leitura gera `PropostaInconsistenteException`, com a invariante `"<campo> com valor desconhecido"`.
  - O padrão do driver gravaria o nome C# (`EmProcessamento`) ou o número, e é por isso que a conversão é explícita.
  - Um teste garante que os textos da `TextosEnum` são idênticos aos do `MotorCreditoJsonContext`, então JSON e MongoDB não divergem.
- **`MapeadorProposta`** e **`MapeadorAuditoria`** (`internal static`): métodos `ParaDocumento` e `ParaEntidade`.
  - A leitura não verifica as invariantes entre campos; isso é papel do `DecisorReprocessamento`. Assim, a consulta (spec 09) consegue mostrar até um documento inconsistente.
  - O `Id` do documento não vai para a entidade.

Exemplo de documento de proposta já decidida e publicada:

```text
{ _id: ObjectId, idProposta: "PROP-2026-001", documentoCpf: "12345678901",
  valorSolicitado: Decimal128("25000"), rendaMensal: Decimal128("8000"),
  status: "APROVADA", criadoEm: ISODate, pontuacaoScore: 750, faixaRisco: "BAIXO",
  limiteAprovado: Decimal128("25000"), avaliadoEm: ISODate, publicadoEm: ISODate }
```

### 4.5 Configuração, cliente e índices (infraestrutura)

Namespace `MotorCredito.Infraestrutura.Mongo`.

- **`ConfiguracaoMongo`**: `sealed record` com `Uri`, `BancoDeDados`, `ColecaoPropostas` e `ColecaoAuditoria`, e o método estático `Ler(Func<string, string?> lerVariavel)`. É o mesmo padrão do `ConfiguracaoPoller` da spec 03: os testes passam um dicionário em vez das variáveis reais. Variável ausente ou vazia gera `InvalidOperationException`, com o nome da variável e sem valor nenhum na mensagem.
- **`FabricaClienteMongo`**: classe `static` com:
  - `MongoClientSettings CriarConfiguracoes(string uri)`: parte de `MongoClientSettings.FromConnectionString(uri)` e define `MaxConnectionPoolSize = 5`, `ServerSelectionTimeout = 5 s` e `ConnectTimeout = 5 s`. `RetryWrites` e `RetryReads` ficam no padrão (ligados). Os três valores são constantes da classe, com um comentário explicando o porquê (RN-13);
  - `IMongoClient Criar(ConfiguracaoMongo configuracao)`: `new MongoClient(CriarConfiguracoes(configuracao.Uri))`.
- **`IndicesMongo`**: classe `static` com `Task CriarAsync(IMongoDatabase banco, ConfiguracaoMongo configuracao, CancellationToken cancellationToken)`.

  | Coleção | Chave | Opções | Nome |
  | --- | --- | --- | --- |
  | `ColecaoPropostas` | `{ idProposta: 1 }` | `Unique = true` | `ux_idProposta` |
  | `ColecaoAuditoria` | `{ idProposta: 1, evento: 1 }` | `Unique = true` | `ux_idProposta_evento` |

  Usa `CreateOneAsync`, que não faz nada quando o índice já existe com a mesma definição. Se a coleção já tiver documentos duplicados, o MongoDB recusa o índice, e a exceção do driver sobe sem tratamento (EC-14).

### 4.6 `PropostaRepository`

`sealed`, implementa `IPropostaRepository`. O construtor recebe `IMongoCollection<PropostaDocumento>`, o que permite testar a validação dos argumentos com uma coleção falsa. Há também um método estático `Criar(IMongoDatabase, ConfiguracaoMongo)`, que pega a coleção pelo nome configurado.

| Método | Operação no MongoDB | Retorno |
| --- | --- | --- |
| `RegistrarRecebimentoAsync` | `FindOneAndUpdateAsync`, filtro `idProposta`, `$setOnInsert` com todos os campos de entrada + `status: "EM_PROCESSAMENTO"` + `criadoEm`, `IsUpsert = true`, `ReturnDocument.After` | A proposta, nova ou existente |
| `RegistrarDecisaoAsync` | `FindOneAndUpdateAsync`, filtro `idProposta` **e** `status: "EM_PROCESSAMENTO"`, `$set` de `status`, `pontuacaoScore`, `faixaRisco`, `limiteAprovado` e `avaliadoEm`, `ReturnDocument.After` | A proposta atualizada, ou `null` se o filtro não encontrou nada |
| `MarcarPublicadaAsync` | `UpdateOneAsync`, filtro `idProposta` **e** `status` em `["APROVADA", "REPROVADA"]` **e** `publicadoEm` não existe, `$set` de `publicadoEm` | `true` se `ModifiedCount == 1`; senão, `false` |
| `ObterAsync` | `Find`, filtro `idProposta`, `FirstOrDefaultAsync` | A proposta, ou `null` |

- Todas as datas passam por `DatasUtc.ExigirUtc` antes de qualquer acesso ao banco.
- **Corrida no upsert (EC-02).** Duas execuções simultâneas com o mesmo `idProposta` podem tentar inserir ao mesmo tempo. Uma delas recebe erro de chave duplicada (código `11000`). Nesse caso, e **só** nele, o método repete a mesma operação **uma vez**: na segunda vez, o documento já existe, e o upsert só o devolve. Essa é a exceção da RN-12.
- O `status` da decisão vem de `TransicoesProposta.StatusDaDecisao(resposta.Decisao)`.

### 4.7 `AuditoriaRepository`

`sealed`, implementa `IAuditoriaRepository`, com o mesmo padrão de construtor do `PropostaRepository`.

- `RegistrarAsync`: verifica `AvaliadoEm` e `RegistradoEm` com `ExigirUtc` e faz `InsertOneAsync`. Uma `MongoWriteException` com `WriteError.Category == ServerErrorCategory.DuplicateKey` vira `JaExistia`. Qualquer outro erro sobe sem tratamento.
- `ListarPorPropostaAsync`: `Find` por `idProposta`, ordenado por `registradoEm` crescente. Sem registros, devolve uma lista vazia.

### 4.8 Projeto `MotorCredito.Infraestrutura.Tests`

- `IsTestProject` = `true`. Pacotes: os mesmos de teste dos outros projetos (com `NSubstitute`) mais `Testcontainers.MongoDb`. `<Using Include="Xunit" />`.
- Referencia só `src/MotorCredito.Infraestrutura`; o domínio vem junto, por transitividade.
- `InternalsVisibleTo` no `MotorCredito.Infraestrutura` para este projeto, para testar os mapeadores e a `TextosEnum`, que são `internal`.
- **Testes de integração:**
  - ficam numa pasta `Integracao/`, com `[Trait("Category", "Integracao")]`;
  - usam uma *fixture* do xUnit (`IAsyncLifetime`) que sobe **um** container `MongoDbContainer` por classe de teste, com a imagem `mongo:8.3.17` (a mesma do `docker-compose.yml`);
  - cada teste usa um banco com nome único (`teste_<guid>`) e cria os índices com `IndicesMongo.CriarAsync`.
- **Testes unitários de forma do BSON:** usam `documento.ToBsonDocument()` e `BsonSerializer.Deserialize<T>(bsonDocument)`, que funcionam em memória, sem servidor.

### 4.9 Testes de arquitetura

- `SolutionTests`: 15 projetos, sendo 7 em `src/` e 8 em `tests/`.
- `ReferenciasEntreProjetosTests`: novo teste, `Infraestrutura.Tests` referencia só `Infraestrutura`.
- `PacotesTests`: novo teste, só `MotorCredito.Infraestrutura` tem `PackageReference` para `MongoDB.Driver`.

### 4.10 README

Na seção 10, abaixo da tabela, entra a frase: "Os testes de integração sobem containers com Testcontainers e precisam do Docker rodando. Sem o Docker, rode só os unitários com `dotnet test --filter \"Category!=Integracao\"`." Nenhuma seção é renumerada.

---

## 5. Testes

### 5.1 Unitários — `MotorCredito.Dominio.Tests`

| Teste | Classe | Cobre |
| --- | --- | --- |
| `Deve_devolver_acao_da_tabela_Quando_proposta_e_consistente` (`[Theory]`, as 5 combinações: em processamento; aprovada e reprovada sem `publicadoEm`; aprovada e reprovada com `publicadoEm`) | `DecisorReprocessamentoTests` | RN-08, CA-05 |
| `Deve_lancar_PropostaInconsistente_Quando_invariante_e_violada` (`[Theory]`, um caso por invariante da RN-09, incluindo status `0`) | `DecisorReprocessamentoTests` | RN-09, EC-09 |
| `Deve_nao_expor_cpf_Quando_proposta_e_inconsistente` | `DecisorReprocessamentoTests` | RN-09 |
| `Deve_lancar_ArgumentNull_Quando_proposta_e_nula` | `DecisorReprocessamentoTests` | RN-08 |
| `Deve_converter_decisao_em_status_Quando_decisao_e_definida` (`[Theory]`, 2 casos) | `TransicoesPropostaTests` | RN-05 |
| `Deve_lancar_Quando_decisao_nao_e_definida` | `TransicoesPropostaTests` | RN-05 |
| `Deve_herdar_de_MotorCreditoException_Quando_excecao_e_de_dominio` | `TransicoesPropostaTests` | RN-10 |
| `Deve_truncar_para_milissegundos_em_utc_Quando_data_e_truncada` (`[Theory]`: com *ticks* abaixo de ms, sem fração, em `-03:00`) | `DatasUtcTests` | RN-14, EC-12 |
| `Deve_lancar_ArgumentException_Quando_data_nao_e_utc` | `DatasUtcTests` | RN-14, EC-11 |

### 5.2 Unitários — `MotorCredito.Infraestrutura.Tests`

| Teste | Classe | Cobre |
| --- | --- | --- |
| `Deve_ler_configuracao_Quando_todas_as_variaveis_existem` | `ConfiguracaoMongoTests` | RN-13 |
| `Deve_lancar_com_nome_da_variavel_Quando_variavel_falta` (`[Theory]`, 4 variáveis, ausente e vazia) | `ConfiguracaoMongoTests` | RN-13, EC-15 |
| `Deve_aplicar_pool_e_timeouts_Quando_configuracoes_sao_criadas` | `FabricaClienteMongoTests` | RN-13, CA-07 |
| `Deve_manter_retentativas_do_driver_Quando_configuracoes_sao_criadas` | `FabricaClienteMongoTests` | RN-12 |
| `Deve_usar_os_mesmos_textos_do_json_Quando_enum_vira_texto` (`[Theory]`, os 9 membros) | `TextosEnumTests` | RN-02 |
| `Deve_lancar_PropostaInconsistente_Quando_texto_de_enum_e_desconhecido` (`[Theory]`: `aprovada`, `Aprovada`, `X`, vazio) | `TextosEnumTests` | RN-02, EC-16 |
| `Deve_preservar_valores_Quando_proposta_faz_ida_e_volta` (`[Theory]`: em processamento; aprovada com `publicadoEm`) | `MapeadorPropostaTests` | RN-02 |
| `Deve_gravar_tipos_bson_do_modelo_Quando_proposta_decidida_e_serializada` (`Decimal128`, `DateTime` UTC, `String`, `Int32`, `ObjectId`) | `MapeadorPropostaTests` | RN-02, CA-02 |
| `Deve_omitir_campos_opcionais_Quando_proposta_esta_em_processamento` | `MapeadorPropostaTests` | RN-02, CA-02 |
| `Deve_ignorar_campo_desconhecido_Quando_documento_tem_campo_a_mais` | `MapeadorPropostaTests` | RN-02, EC-08 |
| `Deve_preservar_valores_e_tipos_bson_Quando_auditoria_faz_ida_e_volta` | `MapeadorAuditoriaTests` | RN-02, CA-02 |
| `Deve_lancar_ArgumentException_sem_acessar_banco_Quando_data_nao_e_utc` (`[Theory]`, os 3 métodos com data do `PropostaRepository` e o `RegistrarAsync`, com coleção falsa do NSubstitute que não pode receber chamada) | `ValidacaoArgumentosRepositoryTests` | RN-14, EC-11 |

### 5.3 Integração — `MotorCredito.Infraestrutura.Tests/Integracao` (Testcontainers)

| Teste | Classe | Cobre |
| --- | --- | --- |
| `Deve_criar_indices_unicos_com_nomes_fixos_Quando_indices_sao_criados` | `IndicesMongoTests` | RN-03, CA-03 |
| `Deve_nao_falhar_Quando_indices_sao_criados_duas_vezes` | `IndicesMongoTests` | RN-03, EC-13 |
| `Deve_falhar_Quando_colecao_ja_tem_idProposta_duplicado` | `IndicesMongoTests` | RN-03, EC-14 |
| `Deve_criar_proposta_em_processamento_Quando_recebimento_e_novo` | `PropostaRepositoryTests` | RN-04, CA-04 |
| `Deve_devolver_existente_sem_alterar_Quando_recebimento_se_repete` (segunda chamada com outros valores e outra data) | `PropostaRepositoryTests` | RN-04, CA-04, EC-01 |
| `Deve_manter_um_unico_documento_Quando_recebimentos_sao_concorrentes` (10 chamadas em paralelo com o mesmo `idProposta`) | `PropostaRepositoryTests` | RN-04, EC-02 |
| `Deve_registrar_decisao_Quando_proposta_esta_em_processamento` (`[Theory]`: aprovada, reprovada) | `PropostaRepositoryTests` | RN-05, CA-04 |
| `Deve_devolver_null_sem_alterar_Quando_proposta_ja_tem_decisao` | `PropostaRepositoryTests` | RN-05, EC-03 |
| `Deve_devolver_null_Quando_decisao_e_de_proposta_inexistente` | `PropostaRepositoryTests` | RN-05, EC-04 |
| `Deve_marcar_publicacao_Quando_proposta_decidida_nao_tem_publicadoEm` | `PropostaRepositoryTests` | RN-06, CA-04 |
| `Deve_manter_primeira_data_Quando_publicacao_e_marcada_duas_vezes` | `PropostaRepositoryTests` | RN-06, EC-05 |
| `Deve_nao_marcar_publicacao_Quando_proposta_esta_em_processamento` | `PropostaRepositoryTests` | RN-06, EC-06 |
| `Deve_devolver_proposta_Quando_ela_existe` e `Deve_devolver_null_Quando_proposta_nao_existe` | `PropostaRepositoryTests` | CA-04 |
| `Deve_gravar_data_truncada_em_milissegundos_Quando_data_tem_fracao_menor` | `PropostaRepositoryTests` | RN-14, EC-12 |
| `Deve_seguir_o_fluxo_completo_Quando_proposta_e_recebida_decidida_e_publicada` (recebe → `Decidir` = `AvaliarEPublicar` → decide → `Decidir` = `SomentePublicar` → marca → `Decidir` = `IgnorarDuplicata`) | `PropostaRepositoryTests` | RN-04, RN-05, RN-06, RN-08, CA-05 |
| `Deve_registrar_Quando_auditoria_e_nova` | `AuditoriaRepositoryTests` | RN-07, CA-06 |
| `Deve_devolver_JaExistia_sem_duplicar_Quando_auditoria_se_repete` | `AuditoriaRepositoryTests` | RN-07, CA-06, EC-07 |
| `Deve_listar_em_ordem_de_registro_Quando_proposta_tem_auditoria` | `AuditoriaRepositoryTests` | CA-06 |
| `Deve_devolver_lista_vazia_Quando_proposta_nao_tem_auditoria` | `AuditoriaRepositoryTests` | CA-06 |
| `Deve_falhar_em_menos_de_15_segundos_Quando_mongodb_esta_indisponivel` (URI `mongodb://localhost:1`, sem container) | `ConexaoIndisponivelTests` | RN-13, CA-07, EC-10 |

### 5.4 Arquitetura

| Teste | Cobre |
| --- | --- |
| `Deve_conter_todos_os_projetos_de_src_e_tests_Quando_solution_e_lida` (alterado: 15 projetos, 7 + 8) | RN-15, CA-01 |
| `Deve_referenciar_apenas_Infraestrutura_Quando_projeto_e_Infraestrutura_Tests` | RN-15, CA-08 |
| `Deve_ter_MongoDB_Driver_apenas_na_Infraestrutura_Quando_pacotes_sao_lidos` | RN-01, CA-08 |

Os testes atuais do domínio, das Lambdas, do *poller* e de arquitetura continuam passando sem alteração. Isso inclui o teste que garante que o `MotorCredito.Dominio` não tem pacotes (RN-01).

### 5.5 Verificações manuais

| ID | Comando | Resultado esperado | Cobre |
| --- | --- | --- | --- |
| VM-01 | Com o Docker rodando: `dotnet test --filter "Category=Integracao"` | Todos passam | CA-03, CA-04, CA-06, CA-07 |
| VM-02 | Com o Docker **parado**: `dotnet test --filter "Category!=Integracao"` | Todos passam; nenhum teste unitário depende do Docker | RN-15, CA-01 |
| VM-03 | Ler a seção 10 do README | Frase da seção 4.10 presente; nenhuma seção renumerada | CA-09 |
| VM-04 | Ler a RN-11 e confirmar que nenhum handler foi alterado: `git diff --stat main -- src/MotorCredito.Lambda.*` | Nenhuma linha de saída | RN-11, CA-10 |

---

## 6. Critérios de Aceitação (CA)

- **CA-01** — `dotnet build` termina sem erros e sem warnings, `dotnet test` passa, e a solution tem 15 projetos.
- **CA-02** — Os documentos de proposta e de auditoria têm exatamente os nomes e os tipos BSON da tabela 4.7 da spec 02, com os campos opcionais ausentes enquanto não existem.
- **CA-03** — Os índices `ux_idProposta` e `ux_idProposta_evento` existem, são únicos, e criá-los de novo não gera erro.
- **CA-04** — O `PropostaRepository` cria a proposta uma única vez, grava a decisão uma única vez, marca a publicação uma única vez e nunca sobrescreve um dado já gravado.
- **CA-05** — O `DecisorReprocessamento` devolve a ação da tabela da ADR 0004 para cada estado, e recusa propostas inconsistentes.
- **CA-06** — O `AuditoriaRepository` registra cada `idProposta` + `evento` uma única vez, trata o repetido como `JaExistia` e lista os registros em ordem.
- **CA-07** — O cliente MongoDB usa pool de 5 conexões, e um MongoDB indisponível gera falha em segundos.
- **CA-08** — O `MongoDB.Driver` aparece só no `MotorCredito.Infraestrutura`, e o `MotorCredito.Infraestrutura.Tests` referencia só a infraestrutura.
- **CA-09** — A seção 10 do README avisa que os testes de integração precisam do Docker.
- **CA-10** — A política de falhas (RN-11) está definida para as specs 07 e 08, e nenhum handler foi alterado nesta spec.

---

## 7. Non-Goals

- **Handlers.** Não altera nenhuma Lambda nem o *poller*: o uso destas peças fica para as specs 07 (processador), 08 (despachante) e 09 (consulta).
- **Producer Kafka e cliente do motor** (`IMotorScoreClient`, `FunctionError`): spec 07.
- **Logs.** Os repositórios não registram nada; o formato e o mascaramento do CPF são da spec 05.
- **Fila de mensagens mortas (DLQ), destino de falha e alertas.**
- **Transactional Outbox, transações e *replica set*:** a ADR 0004 deixa como evolução.
- **Autenticação no MongoDB, TTL, migrações de dados e índices além dos dois da ADR 0004.**
- **Retentativas com atraso exponencial (*backoff*) no código:** RN-12.
- **Criação de índices pelo `docker-compose.yml` ou por script:** os índices nascem pelo código, na inicialização das Lambdas (RN-03).

---

## 8. Edge Cases

- **EC-01 — Mesma proposta recebida duas vezes, até com valores diferentes.** O documento existente é devolvido como está, sem alteração. O `idProposta` é a chave, e o primeiro recebimento vale.
- **EC-02 — Dois recebimentos simultâneos da mesma proposta.** Um deles pode receber chave duplicada (`11000`) e repetir a operação uma vez. No fim, existe um único documento, e as duas chamadas devolvem o mesmo conteúdo.
- **EC-03 — Decisão registrada numa proposta que já tem decisão.** Devolve `null`, e nada muda. Isso acontece quando duas execuções concorrentes avaliam a mesma proposta: quem chega depois deve ler de novo e chamar `Decidir` (spec 07). Nesse caso, a decisão pode ser publicada duas vezes, o que é aceito, porque o despachante é idempotente (ADR 0004, item 5).
- **EC-04 — Decisão registrada numa proposta inexistente.** Devolve `null`, e nada é criado.
- **EC-05 — Publicação marcada duas vezes.** A segunda devolve `false` e mantém a primeira data.
- **EC-06 — Publicação marcada antes da decisão.** Devolve `false`, e nada muda.
- **EC-07 — Mesmo registro de auditoria duas vezes.** A segunda devolve `JaExistia`, e a coleção continua com um único documento.
- **EC-08 — Documento com campo desconhecido.** O campo é ignorado na leitura.
- **EC-09 — Proposta inconsistente** (por exemplo, `APROVADA` sem score, ou `REPROVADA` com limite). `Decidir` lança `PropostaInconsistenteException`, com o `idProposta` e a invariante, sem o CPF. Pela RN-11, o handler deixa a exceção subir.
- **EC-10 — MongoDB indisponível.** O driver desiste em uns 5 segundos (`ServerSelectionTimeout`), e a exceção sobe. Pela RN-11, é falha transitória, e o lote é entregue de novo.
- **EC-11 — Data com `Offset` diferente de zero passada a um repositório.** `ArgumentException`, antes de qualquer acesso ao banco.
- **EC-12 — Data com fração abaixo de milissegundo.** O MongoDB guarda em milissegundos. Quem usa `DatasUtc.TruncarParaMilissegundos` antes de gravar lê de volta exatamente o mesmo valor.
- **EC-13 — Índices criados mais de uma vez** (vários *cold starts*). Nenhum erro e nenhum índice duplicado.
- **EC-14 — Coleção com `idProposta` duplicado antes do índice existir.** O MongoDB recusa o índice, e a exceção sobe. Nada é apagado automaticamente.
- **EC-15 — Variável do MongoDB ausente ou vazia.** `InvalidOperationException` com o nome da variável, na inicialização.
- **EC-16 — Enum com texto desconhecido no MongoDB** (alterado à mão, por exemplo). `PropostaInconsistenteException` na leitura.