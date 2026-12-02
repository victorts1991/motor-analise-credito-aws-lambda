#!/usr/bin/env bash
set -euo pipefail

raiz="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"

if [[ "$#" -eq 0 ]]; then
  echo "Uso: ./scripts/aws-local.sh <comando do aws cli>" >&2
  exit 1
fi

if [[ -f "$raiz/.env" ]]; then
  set -a
  source "$raiz/.env"
  set +a
fi

if [[ -z "${LOCALSTACK_ENDPOINT:-}" ]]; then
  echo "Erro: LOCALSTACK_ENDPOINT não está definida. Compare o .env com o .env.example." >&2
  exit 1
fi
if [[ -z "${AWS_DEFAULT_REGION:-}" ]]; then
  echo "Erro: AWS_DEFAULT_REGION não está definida. Compare o .env com o .env.example." >&2
  exit 1
fi
if [[ -z "${AWS_ACCESS_KEY_ID:-}" ]]; then
  echo "Erro: AWS_ACCESS_KEY_ID não está definida. Compare o .env com o .env.example." >&2
  exit 1
fi
if [[ -z "${AWS_SECRET_ACCESS_KEY:-}" ]]; then
  echo "Erro: AWS_SECRET_ACCESS_KEY não está definida. Compare o .env com o .env.example." >&2
  exit 1
fi

if ! command -v aws >/dev/null 2>&1; then
  echo "Erro: AWS CLI v2 não encontrado. Instale-o seguindo https://docs.aws.amazon.com/cli/latest/userguide/getting-started-install.html." >&2
  exit 1
fi

if [[ "$(aws --version 2>&1)" != aws-cli/2* ]]; then
  echo "Erro: é necessário o AWS CLI v2. Instale-o seguindo https://docs.aws.amazon.com/cli/latest/userguide/getting-started-install.html." >&2
  exit 1
fi

unset AWS_PROFILE AWS_DEFAULT_PROFILE AWS_SESSION_TOKEN
export AWS_PAGER=
export AWS_DEFAULT_REGION AWS_ACCESS_KEY_ID AWS_SECRET_ACCESS_KEY

exec aws --endpoint-url "$LOCALSTACK_ENDPOINT" "$@"
