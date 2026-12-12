# Changelog

Histórico de mudanças do projeto, da mais recente para a mais antiga. Formato inspirado no [Keep a Changelog](https://keepachangelog.com/pt-BR/1.1.0/). Regras na spec 00, seção 4.8.

## 2026-12-12

### Adicionado

- Spec 06 implementada: cálculo determinístico de score, validação do request e handler da Lambda `motor-regras-score` com logs estruturados.

### Verificado

- Build e `dotnet test` passam por completo; VMs 01–07 confirmadas pelo usuário.

## 2026-12-05

### Adicionado

- Spec 05 implementada: máscara e sanitização de CPF, registro de log JSON com campos fechados e correlação, e cobertura de testes.

### Alterado

- `processador-proposta` e `despachante-notificacao` passaram a registrar eventos JSON por invocação; README e instruções de C# atualizados.

### Verificado

- Build e `dotnet test` completo passaram; VMs 01–06 confirmadas pelo usuário.

## 2026-12-03

### Adicionado

- Spec 04 implementada: repositórios MongoDB idempotentes, índices únicos, mapeamento BSON, regras de reprocessamento e testes unitários/de integração.

### Alterado

- Solution ampliada para 15 projetos; README documenta os requisitos Docker para testes de integração.
- Spec 04: exceções de enum desconhecido preservam o `idProposta`, e a validação de UTC cobre os quatro métodos de repositório.

### Corrigido

- Corrida no upsert reconhece chave duplicada `11000` tanto em `MongoCommandException` quanto em `MongoWriteException`, repetindo a operação uma única vez.

## 2026-12-02

### Adicionado

- Spec 03 implementada: ambiente local com Kafka, MongoDB, AKHQ, LocalStack e poller, além dos scripts de apoio e testes automatizados.
- ADR 0005: decisão de usar o poller somente no ambiente local e o AWS CLI v2 nos scripts.

### Alterado

- ADR 0003: status atualizado para registrar a ativação do plano B.
- README, spec 00 e instruções de C# atualizados para documentar o poller e o ambiente local.

### Corrigido

- Consumidores do poller executados em paralelo; teste cobre o encerramento após cancelamento sem mensagens.
- Healthcheck do LocalStack usa `python3` com `urllib.request`, pois a imagem não contém `curl`.

## 2026-11-28

### Adicionado

- Seção 14 do README (Como Estudar o Projeto), com um roteiro de leitura do repositório em 6 etapas.
- Chamada para o roteiro no fim da seção 1 do README.

## 2026-11-27

### Adicionado

- Contratos de eventos, requests/responses de score, entidades e enums no projeto `MotorCredito.Dominio`.
- Conversão estrita de enums, datas UTC e contexto JSON gerado por source generator.
- Leitura e validação dos contratos, com erros ordenados e sem exposição de valores do payload.
- Projeto `MotorCredito.Dominio.Tests` e cobertura automatizada para os contratos e validadores.

### Alterado

- Solution ampliada para 12 projetos; testes de arquitetura validam a nova contagem e referência do domínio.
- Spec 02 implementada.
- `_context/memory.md` deixa de registrar a quantidade de testes.
- Diagrama de arquitetura do README trocado por um diagrama de sequência, incluindo o passo que marca `publicadoEm`.
- Spec 00: specs numeradas de `00` a `09`.

### Removido

- Arquivo `conteudo-projeto.txt`, enviado por engano.
- Spec 10 (roteiro de teste ponta a ponta): os cenários da seção 11 do README passam a ser critérios de aceite da spec 09, e o script de publicação de eventos de teste passa para a spec 03.

## 2026-11-21

### Adicionado

- Spec 01 implementada: solution `.slnx`, projetos de domínio, infraestrutura, quatro Lambdas e projetos de testes.
- Configuração `.NET 10`, pacotes centralizados e script de empacotamento das quatro Lambdas.
- Linha de testes de arquitetura na seção 10 do README.
- Spec 00 — constituição e convenções do projeto, incluindo o modelo de spec.
- `_context/memory.md` e `_context/changelog.md`.
- ADRs 0001 a 0004.
- Arquivos do Copilot em `.github/`: instruções globais, instruções para `src/` e `tests/` e o prompt `implementar-especificacao`.
- `.gitignore` padrão do .NET, ignorando também `.env` e `dist/`.

### Alterado

- README reescrito para C# / .NET 10.
- Specs movidas para `_context/specs/` e renumeradas de `00` a `10`.
- Specs 01 e 02 trocadas de ordem: a estrutura da solution vem antes dos contratos, porque os contratos são implementados dentro dos projetos que ela cria.
- Ciclo de vida da proposta no README: removido o estado `RECEBIDA`.
- Spec 00: verificações manuais (`VM-NN`) e testes de arquitetura (`Category=Arquitetura`) passam a fazer parte da rastreabilidade de testes.
- Instruções de testes do Copilot: regras para os testes de arquitetura.