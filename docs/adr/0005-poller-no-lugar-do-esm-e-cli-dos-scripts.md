# ADR 0005 — Poller local no lugar do ESM e CLI dos scripts

- **Status:** Aceita
- **Data:** 2026-12-02

## Contexto

A prova exigida pela ADR 0003 foi executada no LocalStack `2026.10.8`, no plano freemium, e mostrou que o ESM com Kafka *self-managed* não está disponível:

- **Variante A:** `InvalidParameterValueException: Required 'sourceAccessConfigurations' parameter is missing`.
- **Variante B:** `NotImplemented: Unsupported event source mapping source service`.

Também é necessário escolher uma CLI para acessar o LocalStack. O `awslocal` foi descontinuado em favor de `lstk`, mas não é preciso instalar uma CLI específica do LocalStack na máquina.

## Decisão

1. Ativar o plano B da ADR 0003: um *poller* em .NET consome os tópicos Kafka e invoca as Lambdas no LocalStack com o formato `KafkaEvent`. Ele substitui o ESM **somente no ambiente local**; na AWS, o ESM continua sendo o gatilho real.
2. Na máquina do desenvolvedor, usar o AWS CLI v2 por meio de `scripts/aws-local.sh`. Dentro do container do LocalStack, usar o `awslocal` já disponível na imagem. Não exigir a instalação de `lstk` ou `awslocal` na máquina.

## Alternativas consideradas

| Alternativa | Por que não agora |
| --- | --- |
| Plano pago do LocalStack | Tem custo e depende de licença; precisa da aprovação do tech lead. |
| *Poller* em script (`kcat` + AWS CLI) | Controle fraco de lote e de offset, e ensina pouco. |
| AWS Emulator | Ainda muito novo; não se sabe se cobre Lambda .NET. |
| `lstk` ou `awslocal` na máquina | O `lstk` exige mais uma instalação e um login; o `awslocal` foi descontinuado. |

## Consequências

**Positivas**

- O fluxo local roda sem licença paga e usa o mesmo formato de evento da AWS.
- Os scripts usam o AWS CLI v2 já conhecido, sem exigir uma CLI adicional na máquina.

**Negativas**

- O *poller* não existe na AWS real; nela, o ESM faz esse papel.
- O ESM oferece recursos que o *poller* não emula: escala de *pollers*, destino de falha e janela de lote configurável.

## Quando revisitar

Se o plano do LocalStack mudar, se o AWS Emulator passar a cobrir Lambda e ESM com Kafka, ou antes de levar o fluxo para a AWS.
