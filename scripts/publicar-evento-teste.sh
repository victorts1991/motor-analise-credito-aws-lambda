#!/usr/bin/env bash
set -euo pipefail

raiz="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
cd "$raiz"

uso() {
  cat <<'USO'
Uso: ./scripts/publicar-evento-teste.sh [--id <idProposta>] [--avaliada] [--arquivo <caminho>] [--ajuda]
USO
}

if [[ -f "$raiz/.env" ]]; then
  set -a
  source "$raiz/.env"
  set +a
fi

id_proposta="PROP-2026-001"
avaliada=false
arquivo=""

while [[ "$#" -gt 0 ]]; do
  case "$1" in
    --id)
      if [[ "$#" -lt 2 ]]; then
        echo "Erro: --id exige um valor." >&2
        uso >&2
        exit 1
      fi
      id_proposta="$2"
      shift 2
      ;;
    --avaliada)
      avaliada=true
      shift
      ;;
    --arquivo)
      if [[ "$#" -lt 2 || -z "$2" ]]; then
        echo "Erro: --arquivo exige um caminho." >&2
        uso >&2
        exit 1
      fi
      arquivo="$2"
      shift 2
      ;;
    --ajuda)
      uso
      exit 0
      ;;
    *)
      echo "Erro: opção desconhecida: $1" >&2
      uso >&2
      exit 1
      ;;
  esac
done

export LC_ALL=C
if [[ ! "$id_proposta" =~ ^[A-Za-z0-9_-]{1,64}$ ]]; then
  echo "Erro: idProposta inválido; use de 1 a 64 caracteres ASCII (letras, dígitos, - e _)." >&2
  exit 1
fi

if [[ -z "${KAFKA_BOOTSTRAP_SERVERS:-}" ]]; then
  echo "Erro: KAFKA_BOOTSTRAP_SERVERS não está definida. Compare o .env com o .env.example." >&2
  exit 1
fi
if [[ -z "${TOPICO_PROPOSTAS_RECEBIDAS:-}" ]]; then
  echo "Erro: TOPICO_PROPOSTAS_RECEBIDAS não está definida. Compare o .env com o .env.example." >&2
  exit 1
fi
if [[ -z "${TOPICO_PROPOSTAS_AVALIADAS:-}" ]]; then
  echo "Erro: TOPICO_PROPOSTAS_AVALIADAS não está definida. Compare o .env com o .env.example." >&2
  exit 1
fi

if [[ -n "$arquivo" ]]; then
  if [[ ! -f "$arquivo" ]]; then
    echo "Erro: arquivo não encontrado: $arquivo" >&2
    exit 1
  fi
  if ! awk 'NR > 1 { exit 1 } length($0) == 0 { exit 1 } END { if (NR != 1) exit 1 }' "$arquivo"; then
    echo "Erro: o arquivo precisa conter exatamente uma linha não vazia." >&2
    exit 1
  fi
  payload="$(<"$arquivo")"
elif [[ "$avaliada" == true ]]; then
  agora="$(date -u '+%Y-%m-%dT%H:%M:%S').000Z"
  payload="{\"idProposta\":\"$id_proposta\",\"decisao\":\"APROVADA\",\"pontuacaoScore\":750,\"faixaRisco\":\"BAIXO\",\"limiteAprovado\":25000,\"avaliadoEm\":\"$agora\"}"
else
  payload="{\"idProposta\":\"$id_proposta\",\"documentoCpf\":\"12345678901\",\"valorSolicitado\":25000,\"rendaMensal\":8000}"
fi

if ! docker compose ps --status running --services kafka | grep -qx kafka; then
  echo "Kafka não está rodando. Suba o ambiente com docker compose up -d --wait." >&2
  exit 1
fi

if [[ "$avaliada" == true ]]; then
  topico="$TOPICO_PROPOSTAS_AVALIADAS"
else
  topico="$TOPICO_PROPOSTAS_RECEBIDAS"
fi

printf '%s|%s\n' "$id_proposta" "$payload" |
  docker compose exec -T kafka /opt/kafka/bin/kafka-console-producer.sh \
    --bootstrap-server "$KAFKA_BOOTSTRAP_SERVERS" \
    --topic "$topico" \
    --reader-property parse.key=true \
    --reader-property key.separator='|'

echo "Evento publicado em $topico com chave $id_proposta."
