# Memória do Projeto

> Estado **atual** do projeto. Leia antes de começar qualquer spec e reescreva ao terminar (regras na spec 00, seção 4.8).

**Última atualização:** 2026-12-12

## Estado das specs

| Spec | Título | Status |
| --- | --- | --- |
| 00 | Constituição e convenções | Implementada |
| 01 | Estrutura da solution e empacotamento .NET | Implementada |
| 02 | Contratos de eventos e modelo de dados | Implementada |
| 03 | Ambiente Docker e LocalStack | Implementada |
| 04 | Idempotência, resiliência e tratamento de falhas | Implementada |
| 05 | Observabilidade e proteção de dados | Implementada |
| 06 | Lambda motor-regras-score | Implementada |
| 07 | Lambda processador-proposta | Rascunho |
| 08 | Lambda despachante-notificacao | Rascunho |
| 09 | Lambda consulta-proposta | Rascunho |

## Próximo passo

Implementar a spec 07 — Lambda processador-proposta.

## Decisões vigentes

- [ADR 0001](../docs/adr/0001-invocacao-sincrona-entre-lambdas.md) — invocação síncrona processador → motor
- [ADR 0002](../docs/adr/0002-runtime-dotnet10-gerenciado-vs-native-aot.md) — runtime `dotnet10` gerenciado
- [ADR 0003](../docs/adr/0003-emulador-local-localstack.md) — LocalStack com o plano B ativado
- [ADR 0004](../docs/adr/0004-idempotencia-e-publicacao-no-kafka.md) — idempotência e publicação no Kafka
- [ADR 0005](../docs/adr/0005-poller-no-lugar-do-esm-e-cli-dos-scripts.md) — poller local no lugar do ESM e CLI dos scripts

## Ferramentas validadas

- .NET SDK 10.0.404 e Amazon.Lambda.Tools 7.0.0; AWS CLI 2.19.4; Docker 28.0.4.
- `dotnet build` sem erros nem warnings; `dotnet test` passa por completo.
- LocalStack 2026.10.8: quatro Lambdas `dotnet10` (`x86_64`) criadas e invocadas; VMs 01–23 e 26–31 passaram, conforme confirmação do usuário.
- Spec 05: build e `dotnet test` passam por completo; VMs 01–06 confirmadas pelo usuário.
- Spec 06: build e `dotnet test` passam por completo; VMs 01–07 confirmadas pelo usuário.

## Armadilhas descobertas

- A imagem do LocalStack não contém `curl`; use `python3` com `urllib.request` nos healthchecks.
- O plano gratuito do LocalStack não cria ESM com Kafka *self-managed*; o poller faz esse papel apenas localmente (ADR 0005).
- Se uma pasta montada pelo Compose não existir, o Docker cria uma pasta vazia; depois disso, `mv origem dist` move para dentro dela em vez de renomeá-la.
- O `JsonStringEnumConverter` padrão aceita espaços e listas separadas por vírgula; os enums do domínio usam `EnumEstritoConverter`.
- Data sem fuso explícito é interpretada no fuso da máquina pelo conversor padrão.
- O payload JSON `null` desserializa sem exceção no .NET 10; `LeitorDeContratos` trata esse retorno como inválido.
- A solution usa o formato `.slnx`, com pastas virtuais `src` e `tests`.
- O poller mantém seu formato de log próprio; a spec 05 não altera seus logs.

## Pendências

- Confirmar se o uso se enquadra no plano Hobby do LocalStack.
- A spec 07 deve truncar para milissegundos as datas obtidas do `TimeProvider` (EC-18 da spec 02).
- O uso de reflexão pelo `EnumEstritoConverter` deve ser revisto se o Native AOT for adotado (ADR 0002).
- O poller continua com o formato de log próprio, conforme Non-Goals da spec 05.
