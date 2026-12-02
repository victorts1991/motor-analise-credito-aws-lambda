#!/usr/bin/env bash
set -euo pipefail

if [[ -z "${LOCALSTACK_AUTH_TOKEN:-}" ]]; then
  echo "Erro: variável obrigatória LOCALSTACK_AUTH_TOKEN não foi definida." >&2
  exit 1
fi
if [[ -z "${AWS_DEFAULT_REGION:-}" ]]; then
  echo "Erro: variável obrigatória AWS_DEFAULT_REGION não foi definida." >&2
  exit 1
fi
if [[ -z "${LAMBDA_ARCHITECTURE:-}" ]]; then
  echo "Erro: variável obrigatória LAMBDA_ARCHITECTURE não foi definida." >&2
  exit 1
fi
if [[ -z "${FUNCAO_PROCESSADOR_PROPOSTA:-}" ]]; then
  echo "Erro: variável obrigatória FUNCAO_PROCESSADOR_PROPOSTA não foi definida." >&2
  exit 1
fi
if [[ -z "${FUNCAO_MOTOR_REGRAS_SCORE:-}" ]]; then
  echo "Erro: variável obrigatória FUNCAO_MOTOR_REGRAS_SCORE não foi definida." >&2
  exit 1
fi
if [[ -z "${FUNCAO_DESPACHANTE_NOTIFICACAO:-}" ]]; then
  echo "Erro: variável obrigatória FUNCAO_DESPACHANTE_NOTIFICACAO não foi definida." >&2
  exit 1
fi
if [[ -z "${FUNCAO_CONSULTA_PROPOSTA:-}" ]]; then
  echo "Erro: variável obrigatória FUNCAO_CONSULTA_PROPOSTA não foi definida." >&2
  exit 1
fi
if [[ -z "${TOPICO_PROPOSTAS_RECEBIDAS:-}" ]]; then
  echo "Erro: variável obrigatória TOPICO_PROPOSTAS_RECEBIDAS não foi definida." >&2
  exit 1
fi
if [[ -z "${TOPICO_PROPOSTAS_AVALIADAS:-}" ]]; then
  echo "Erro: variável obrigatória TOPICO_PROPOSTAS_AVALIADAS não foi definida." >&2
  exit 1
fi
if [[ -z "${KAFKA_BOOTSTRAP_SERVERS:-}" ]]; then
  echo "Erro: variável obrigatória KAFKA_BOOTSTRAP_SERVERS não foi definida." >&2
  exit 1
fi
if [[ -z "${MONGODB_URI:-}" ]]; then
  echo "Erro: variável obrigatória MONGODB_URI não foi definida." >&2
  exit 1
fi
if [[ -z "${MONGODB_DATABASE:-}" ]]; then
  echo "Erro: variável obrigatória MONGODB_DATABASE não foi definida." >&2
  exit 1
fi
if [[ -z "${COLECAO_PROPOSTAS:-}" ]]; then
  echo "Erro: variável obrigatória COLECAO_PROPOSTAS não foi definida." >&2
  exit 1
fi
if [[ -z "${COLECAO_AUDITORIA_PROPOSTAS:-}" ]]; then
  echo "Erro: variável obrigatória COLECAO_AUDITORIA_PROPOSTAS não foi definida." >&2
  exit 1
fi

if ! command -v awslocal >/dev/null 2>&1; then
  echo "Erro: awslocal não foi encontrado na imagem do LocalStack." >&2
  exit 1
fi

for pacote in motor-regras-score.zip processador-proposta.zip despachante-notificacao.zip consulta-proposta.zip; do
  if [[ ! -f "/opt/motor-credito/dist/$pacote" ]]; then
    echo "Pacote $pacote não encontrado. Rode ./scripts/empacotar-lambdas.sh e recrie o container do LocalStack." >&2
    exit 1
  fi
done

policy='{"Version":"2012-10-17","Statement":[{"Effect":"Allow","Principal":{"Service":"lambda.amazonaws.com"},"Action":"sts:AssumeRole"}]}'
role_arn="$(awslocal iam create-role \
  --role-name motor-credito-lambda \
  --assume-role-policy-document "$policy" \
  --query Role.Arn \
  --output text)"

criar_lambda() {
  local nome="$1"
  local arquivo="$2"
  local handler="$3"
  local timeout="$4"
  local variaveis="$5"

  awslocal lambda create-function \
    --function-name "$nome" \
    --runtime dotnet10 \
    --architectures "$LAMBDA_ARCHITECTURE" \
    --role "$role_arn" \
    --handler "$handler" \
    --zip-file "fileb:///opt/motor-credito/dist/$arquivo" \
    --timeout "$timeout" \
    --memory-size 512 \
    --environment "$variaveis" >/dev/null
  awslocal lambda wait function-active-v2 --function-name "$nome"
}

criar_lambda \
  "$FUNCAO_MOTOR_REGRAS_SCORE" \
  motor-regras-score.zip \
  'MotorCredito.Lambda.MotorRegrasScore::MotorCredito.Lambda.MotorRegrasScore.Function::FunctionHandler' \
  15 \
  '{"Variables":{}}'

criar_lambda \
  "$FUNCAO_PROCESSADOR_PROPOSTA" \
  processador-proposta.zip \
  'MotorCredito.Lambda.ProcessadorProposta::MotorCredito.Lambda.ProcessadorProposta.Function::FunctionHandler' \
  60 \
  "{\"Variables\":{\"KAFKA_BOOTSTRAP_SERVERS\":\"$KAFKA_BOOTSTRAP_SERVERS\",\"TOPICO_PROPOSTAS_AVALIADAS\":\"$TOPICO_PROPOSTAS_AVALIADAS\",\"MONGODB_URI\":\"$MONGODB_URI\",\"MONGODB_DATABASE\":\"$MONGODB_DATABASE\",\"COLECAO_PROPOSTAS\":\"$COLECAO_PROPOSTAS\",\"FUNCAO_MOTOR_REGRAS_SCORE\":\"$FUNCAO_MOTOR_REGRAS_SCORE\"}}"

criar_lambda \
  "$FUNCAO_DESPACHANTE_NOTIFICACAO" \
  despachante-notificacao.zip \
  'MotorCredito.Lambda.DespachanteNotificacao::MotorCredito.Lambda.DespachanteNotificacao.Function::FunctionHandler' \
  30 \
  "{\"Variables\":{\"MONGODB_URI\":\"$MONGODB_URI\",\"MONGODB_DATABASE\":\"$MONGODB_DATABASE\",\"COLECAO_AUDITORIA_PROPOSTAS\":\"$COLECAO_AUDITORIA_PROPOSTAS\"}}"

criar_lambda \
  "$FUNCAO_CONSULTA_PROPOSTA" \
  consulta-proposta.zip \
  'MotorCredito.Lambda.ConsultaProposta::MotorCredito.Lambda.ConsultaProposta.Function::FunctionHandler' \
  15 \
  "{\"Variables\":{\"MONGODB_URI\":\"$MONGODB_URI\",\"MONGODB_DATABASE\":\"$MONGODB_DATABASE\",\"COLECAO_PROPOSTAS\":\"$COLECAO_PROPOSTAS\",\"COLECAO_AUDITORIA_PROPOSTAS\":\"$COLECAO_AUDITORIA_PROPOSTAS\"}}"

url="$(awslocal lambda create-function-url-config \
  --function-name "$FUNCAO_CONSULTA_PROPOSTA" \
  --auth-type NONE \
  --query FunctionUrl \
  --output text)"
awslocal lambda add-permission \
  --function-name "$FUNCAO_CONSULTA_PROPOSTA" \
  --statement-id FunctionURLAllowPublicAccess \
  --action lambda:InvokeFunctionUrl \
  --principal '*' \
  --function-url-auth-type NONE

printf 'Lambdas criadas: %s, %s, %s, %s\n' \
  "$FUNCAO_MOTOR_REGRAS_SCORE" \
  "$FUNCAO_PROCESSADOR_PROPOSTA" \
  "$FUNCAO_DESPACHANTE_NOTIFICACAO" \
  "$FUNCAO_CONSULTA_PROPOSTA"
printf 'Function URL (%s): %s\n' "$FUNCAO_CONSULTA_PROPOSTA" "$url"
